package main

import (
	"bytes"
	"crypto/rand"
	"errors"
	"fmt"
	"math/big"
	"os"
	"path/filepath"
	"regexp"
	"strconv"
	"strings"
	"time"
)

// room is a list of lines that only grows. Everything about its game follows from them, except whether a move is
// allowed: that only the apps know. Every method needs the lock of the server.
type room struct {
	code     string
	version  int
	kind     string // "first" or "full"
	stranger bool
	tokens   []string // one for every seat that is taken
	lines    []string
	changed  chan struct{} // closed when a line comes, and a new one then

	// What the lines say.
	number int      // of the game, 0 before the first one
	x      int      // the seat that plays X
	turns  []string // the lines of the turns of this game
	over   string   // the line that ended this game
	again  [2]bool
	left   [2]bool

	deadline time.Time // zero while no clock runs
	touched  time.Time // when the last line came
	seen     [2]time.Time
	asking   [2]int // reads that wait at this moment
}

// refusal is an answer that is no success: a status of HTTP and one word for the app.
type refusal struct {
	status int
	word   string
}

func (r refusal) Error() string { return r.word }

const (
	letters    = "ABCDEFGHJKMNPQRSTUVWXYZ23456789"
	codeLength = 6
	longest    = 400 // bytes of a line; a turn over three boards with a card has about 80

	firstTurnMore = 15 * time.Second // the other player may still look at something else
	grace         = 3 * time.Second  // for a slow connection
	keptFor       = 7 * 24 * time.Hour
)

var (
	codeShape   = regexp.MustCompile("^[" + letters + "]{6}$")
	secretShape = regexp.MustCompile("^[A-Za-z0-9]{20,64}$")
	turnShape   = regexp.MustCompile(`^(turn|last) ([0-9]{1,4}) ([ -~]+)$`)
)

func newCode() string {
	code := make([]byte, codeLength)
	for i := range code {
		code[i] = letters[dice(len(letters))]
	}
	return string(code)
}

func dice(sides int) int {
	n, err := rand.Int(rand.Reader, big.NewInt(int64(sides)))
	if err != nil {
		panic(err)
	}
	return int(n.Int64())
}

func (r *room) isGoingOn() bool { return r.number > 0 && r.over == "" }

// seatOf tells who plays a turn: the odd ones are X.
func (r *room) seatOf(turn int) int {
	if turn%2 == 1 {
		return r.x
	}
	return 1 - r.x
}

// take follows a line, one that comes now or one from a file.
func (r *room) take(line string) {
	r.lines = append(r.lines, line)
	words := strings.Fields(line)
	seat := func() int { return int(words[len(words)-1][0] - '0') }
	switch words[0] {
	case "game":
		r.number++
		r.x, r.turns, r.over, r.again = seat(), nil, "", [2]bool{}
	case "turn", "last":
		r.turns = append(r.turns, line)
		if words[0] == "last" {
			r.over = line
		}
	case "resign", "stop", "timeout":
		r.over = line
	case "again":
		r.again[seat()] = true
	case "left":
		r.left[seat()] = true
	}
}

// add writes a line down, first in the file, and tells everybody who waits for it.
func (s *server) add(r *room, line string) error {
	if err := s.write(r, "> "+line); err != nil {
		return err
	}
	r.take(line)
	r.touched = s.now()
	r.deadline = time.Time{}
	if r.stranger && r.isGoingOn() {
		r.deadline = r.touched.Add(s.turn)
		if len(r.turns) == 0 {
			r.deadline = r.deadline.Add(firstTurnMore)
		}
	}
	close(r.changed)
	r.changed = make(chan struct{})
	return nil
}

func (s *server) startGame(r *room) error {
	x := dice(2)
	if r.number > 0 {
		x = 1 - r.x
	}
	return s.add(r, fmt.Sprintf("game %d %s %d %d", r.number+1, r.kind, dice(1<<31-1), x))
}

// expire ends a game whose time is over.
func (s *server) expire(r *room) error {
	if r.deadline.IsZero() || !s.now().After(r.deadline.Add(grace)) {
		return nil
	}
	return s.add(r, fmt.Sprint("timeout ", r.seatOf(len(r.turns)+1)))
}

// say is a line that a player sends. What was written down already is accepted again: the first answer may have been lost.
func (s *server) say(r *room, seat int, line string) error {
	if err := s.expire(r); err != nil {
		return err
	}
	if len(line) > longest {
		return refusal{400, "bad"}
	}
	if turn := turnShape.FindStringSubmatch(line); turn != nil {
		number, _ := strconv.Atoi(turn[2])
		line = fmt.Sprintf("%s %d %s", turn[1], number, turn[3])
		switch {
		case number >= 1 && number <= len(r.turns) && r.seatOf(number) == seat && r.turns[number-1] == line:
			return nil
		case r.over != "" && number == len(r.turns)+1:
			return refusal{409, "over"}
		case !r.isGoingOn() || number != len(r.turns)+1 || r.seatOf(number) != seat:
			return refusal{409, "turn"}
		case len(r.lines) >= s.mostLines+1000:
			return refusal{409, "full"}
		}
		return s.add(r, line)
	}

	own := fmt.Sprint(line, " ", seat)
	switch line {
	case "resign", "stop":
		if r.over == own {
			return nil
		}
		if !r.isGoingOn() {
			return refusal{409, "over"}
		}
		return s.add(r, own)
	case "again":
		switch {
		case r.over == "":
			return refusal{409, "going-on"}
		case r.left[1-seat]:
			return refusal{409, "left"}
		case r.again[seat]:
			return nil
		case len(r.lines) >= s.mostLines:
			return refusal{409, "full"}
		}
		if err := s.add(r, own); err != nil {
			return err
		}
		if r.again[1-seat] {
			return s.startGame(r)
		}
		return nil
	case "left":
		switch {
		case r.isGoingOn():
			return refusal{409, "going-on"}
		case r.number == 0 || r.left[1-seat]:
			return s.remove(r)
		case r.left[seat]:
			return nil
		}
		return s.add(r, own)
	}
	return refusal{400, "bad"}
}

// open makes a room with one player in it.
func (s *server) open(version int, kind string, stranger bool, secret string) (*room, error) {
	if len(s.rooms) >= s.mostRooms {
		return nil, refusal{429, "busy"}
	}
	code := newCode()
	for s.rooms[code] != nil {
		code = newCode()
	}
	r := &room{code: code, version: version, kind: kind, stranger: stranger, changed: make(chan struct{}), touched: s.now()}
	who := "friend"
	if stranger {
		who = "stranger"
	}
	if err := s.write(r, fmt.Sprintf("room %d %s %s", version, kind, who)); err != nil {
		return nil, err
	}
	s.rooms[code] = r
	return r, s.sit(r, secret)
}

// sit gives the next seat of a room away. With the second one the game begins.
func (s *server) sit(r *room, token string) error {
	if err := s.write(r, "seat "+token); err != nil {
		return err
	}
	r.tokens = append(r.tokens, token)
	r.seen[len(r.tokens)-1] = s.now()
	if len(r.tokens) == 2 {
		return s.startGame(r)
	}
	return nil
}

// waiting finds the stranger who has been looking for the longest time and still is.
func (s *server) waiting(version int) *room {
	var first *room
	for _, r := range s.rooms {
		if r.stranger && len(r.tokens) == 1 && r.version == version && s.away(r, 0) < 10*time.Second &&
			(first == nil || r.touched.Before(first.touched)) {
			first = r
		}
	}
	return first
}

// away tells for how long a seat has not been heard from.
func (s *server) away(r *room, seat int) time.Duration {
	if r.asking[seat] > 0 {
		return 0
	}
	return s.now().Sub(r.seen[seat])
}

// sweep ends the games whose time is over and throws away the rooms that nobody needs.
func (s *server) sweep() {
	s.mu.Lock()
	defer s.mu.Unlock()
	for _, r := range s.rooms {
		s.log(s.expire(r))
		if s.now().Sub(r.touched) > keptFor || (r.stranger && len(r.tokens) == 1 && s.away(r, 0) > time.Minute) {
			s.log(s.remove(r))
		}
	}
}

func (s *server) remove(r *room) error {
	delete(s.rooms, r.code)
	close(r.changed)
	r.changed = make(chan struct{})
	return os.Remove(filepath.Join(s.dir, r.code))
}

// write adds a line to the file of a room.
func (s *server) write(r *room, line string) error {
	f, err := os.OpenFile(filepath.Join(s.dir, r.code), os.O_APPEND|os.O_CREATE|os.O_WRONLY, 0o600)
	if err != nil {
		return err
	}
	_, err = f.WriteString(line + "\n")
	return errors.Join(err, f.Close())
}

// load reads the rooms of the time before a restart. Searches for a stranger are over then, and a clock begins again.
func (s *server) load() error {
	files, err := os.ReadDir(s.dir)
	if err != nil {
		return err
	}
	for _, file := range files {
		if !codeShape.MatchString(file.Name()) {
			continue
		}
		path := filepath.Join(s.dir, file.Name())
		info, err := file.Info()
		if err != nil {
			return err
		}
		text, err := os.ReadFile(path)
		if err != nil {
			return err
		}
		// A line without an end was being written when the server stopped.
		whole := text[:bytes.LastIndexByte(text, '\n')+1]
		if len(whole) < len(text) {
			if err := os.Truncate(path, int64(len(whole))); err != nil {
				return err
			}
		}
		r := &room{code: file.Name(), changed: make(chan struct{}), touched: info.ModTime()}
		for line := range strings.Lines(string(whole)) {
			line = strings.TrimSpace(line)
			var who string
			if n, _ := fmt.Sscanf(line, "room %d %s %s", &r.version, &r.kind, &who); n == 3 {
				r.stranger = who == "stranger"
			} else if token, ok := strings.CutPrefix(line, "seat "); ok {
				r.tokens = append(r.tokens, token)
			} else if said, ok := strings.CutPrefix(line, "> "); ok {
				r.take(said)
			}
		}
		if len(r.tokens) == 0 || (r.stranger && len(r.tokens) == 1) {
			if err := os.Remove(path); err != nil {
				return err
			}
			continue
		}
		now := s.now()
		r.seen = [2]time.Time{now, now}
		if r.stranger && r.isGoingOn() {
			r.deadline = now.Add(s.turn + firstTurnMore)
		}
		s.rooms[r.code] = r
		// The power went away between the second seat, or the second wish for another game, and the game itself.
		if len(r.tokens) == 2 && (r.number == 0 || (r.again[0] && r.again[1])) {
			if err := s.startGame(r); err != nil {
				return err
			}
		}
	}
	return nil
}
