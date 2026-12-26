package main

import (
	"crypto/subtle"
	"errors"
	"fmt"
	"io"
	"log"
	"math"
	"net"
	"net/http"
	"net/netip"
	"os"
	"strconv"
	"strings"
	"sync"
	"time"
)

// server keeps the rooms. It passes lines on between two apps and knows nothing about the rules of the game.
type server struct {
	dir  string
	turn time.Duration // for a turn against a stranger
	now  func() time.Time
	wait time.Duration // how long a read waits for a new line

	mostRooms, mostLines int
	newRooms, wrongCodes int // a minute, from one address

	mu     sync.Mutex // ponytail: one lock for all rooms, one for each room when thousands play at once
	rooms  map[string]*room
	counts map[string]int // what each address did in this minute
	minute time.Time
}

func newServer(dir string, turn time.Duration, now func() time.Time) (*server, error) {
	if err := os.MkdirAll(dir, 0o700); err != nil {
		return nil, err
	}
	s := &server{dir: dir, turn: turn, now: now, wait: 25 * time.Second, mostRooms: 10_000, mostLines: 1000,
		newRooms: 10, wrongCodes: 30, rooms: map[string]*room{}, counts: map[string]int{}}
	return s, s.load()
}

func (s *server) log(err error) {
	if err != nil {
		log.Print(err)
	}
}

const mostBytes = 4096

func (s *server) handler() http.Handler {
	mux := http.NewServeMux()
	handle := func(pattern string, f func(q *http.Request, body string, header http.Header) (string, error)) {
		mux.HandleFunc(pattern, func(w http.ResponseWriter, q *http.Request) {
			w.Header().Set("Content-Type", "text/plain; charset=utf-8")
			w.Header().Set("Cache-Control", "no-store")
			// A read may wait, but nobody takes long to send a line.
			http.NewResponseController(w).SetReadDeadline(time.Now().Add(10 * time.Second))
			body, err := io.ReadAll(http.MaxBytesReader(w, q.Body, mostBytes))
			http.NewResponseController(w).SetReadDeadline(time.Time{})
			if err != nil {
				http.Error(w, "bad", http.StatusRequestEntityTooLarge)
				return
			}
			text, err := f(q, strings.TrimSpace(string(body)), w.Header())
			var no refusal
			switch {
			case errors.As(err, &no):
				http.Error(w, no.word, no.status)
			case err != nil:
				s.log(err)
				http.Error(w, "broken", http.StatusInternalServerError)
			default:
				io.WriteString(w, text)
			}
		})
	}
	handle("POST /rooms", s.make)
	handle("POST /rooms/{code}/join", s.join)
	handle("POST /find", s.find)
	handle("GET /rooms/{code}", s.read)
	handle("POST /rooms/{code}", s.post)
	return mux
}

func version(text string) (int, error) {
	n, err := strconv.ParseUint(text, 10, 31)
	if err != nil {
		return 0, refusal{400, "bad"}
	}
	return int(n), nil
}

func (s *server) make(q *http.Request, body string, _ http.Header) (string, error) {
	number, kind, _ := strings.Cut(body, " ")
	v, err := version(number)
	if err != nil || (kind != "first" && kind != "full") {
		return "", refusal{400, "bad"}
	}
	s.mu.Lock()
	defer s.mu.Unlock()
	if s.count(q, "new") > s.newRooms {
		return "", refusal{429, "busy"}
	}
	r, err := s.open(v, kind, false)
	if err != nil {
		return "", err
	}
	return r.code + " " + r.tokens[0], nil
}

func (s *server) join(q *http.Request, body string, _ http.Header) (string, error) {
	v, err := version(body)
	if err != nil {
		return "", err
	}
	s.mu.Lock()
	defer s.mu.Unlock()
	r, err := s.room(q)
	if err != nil {
		return "", err
	}
	switch {
	case r.stranger:
		return "", s.wrongCode(q)
	case len(r.tokens) == 2:
		return "", refusal{409, "full"}
	case r.version != v:
		return "", refusal{409, "version"}
	}
	if err := s.sit(r); err != nil {
		return "", err
	}
	return r.tokens[1], nil
}

func (s *server) find(q *http.Request, body string, _ http.Header) (string, error) {
	v, err := version(body)
	if err != nil {
		return "", err
	}
	s.mu.Lock()
	defer s.mu.Unlock()
	if s.count(q, "new") > s.newRooms {
		return "", refusal{429, "busy"}
	}
	r := s.waiting(v)
	if r != nil {
		err = s.sit(r)
	} else {
		r, err = s.open(v, "full", true)
	}
	if err != nil {
		return "", err
	}
	seat := len(r.tokens) - 1
	return fmt.Sprintf("%s %s %d", r.code, r.tokens[seat], seat), nil
}

func (s *server) read(q *http.Request, _ string, header http.Header) (string, error) {
	s.mu.Lock()
	defer s.mu.Unlock()
	r, seat, err := s.player(q)
	if err != nil {
		return "", err
	}
	from, err := strconv.Atoi(q.URL.Query().Get("from"))
	if err != nil || from < 0 || from > len(r.lines) {
		return "", refusal{400, "from"}
	}
	if from == len(r.lines) {
		changed, wait := r.changed, time.NewTimer(s.wait)
		defer wait.Stop()
		r.asking[seat]++
		s.mu.Unlock()
		select {
		case <-changed:
		case <-wait.C:
		case <-q.Context().Done():
		}
		s.mu.Lock()
		r.asking[seat]--
		r.seen[seat] = s.now()
		if s.rooms[r.code] != r {
			return "", refusal{404, "no-room"}
		}
	}
	if !r.deadline.IsZero() {
		header.Set("X-Left", seconds(max(0, r.deadline.Sub(s.now()))))
	}
	if len(r.tokens) == 2 {
		header.Set("X-Away", seconds(s.away(r, 1-seat)))
	}
	return strings.Join(r.lines[from:], "\n"), nil
}

func seconds(d time.Duration) string { return strconv.Itoa(int(math.Ceil(d.Seconds()))) }

func (s *server) post(q *http.Request, body string, _ http.Header) (string, error) {
	s.mu.Lock()
	defer s.mu.Unlock()
	r, seat, err := s.player(q)
	if err != nil {
		return "", err
	}
	return "", s.say(r, seat, body)
}

// room is the one that the address of the request names. Trying codes out is slowed down.
func (s *server) room(q *http.Request) (*room, error) {
	if s.counts[address(q)+" wrong"] >= s.wrongCodes && s.now().Sub(s.minute) < time.Minute {
		return nil, refusal{429, "busy"}
	}
	r := s.rooms[strings.ToUpper(q.PathValue("code"))]
	if r == nil {
		return nil, s.wrongCode(q)
	}
	return r, nil
}

func (s *server) wrongCode(q *http.Request) error {
	s.count(q, "wrong")
	return refusal{404, "no-room"}
}

// player is the seat whose secret the request shows.
func (s *server) player(q *http.Request) (*room, int, error) {
	r, err := s.room(q)
	if err != nil {
		return nil, 0, err
	}
	shown := []byte(strings.TrimPrefix(q.Header.Get("Authorization"), "Bearer "))
	for seat, token := range r.tokens {
		if subtle.ConstantTimeCompare(shown, []byte(token)) == 1 {
			r.seen[seat] = s.now()
			return r, seat, nil
		}
	}
	s.count(q, "wrong")
	return nil, 0, refusal{403, "seat"}
}

// count is how often this address did something in this minute, with this time.
func (s *server) count(q *http.Request, what string) int {
	if s.now().Sub(s.minute) >= time.Minute {
		s.minute, s.counts = s.now(), map[string]int{}
	}
	key := address(q) + " " + what
	s.counts[key]++
	return s.counts[key]
}

// address is where a request comes from. A proxy on this machine writes it at the end of a header.
func address(q *http.Request) string {
	host, _, _ := net.SplitHostPort(q.RemoteAddr)
	from, _ := netip.ParseAddr(host)
	if passed := q.Header.Values("X-Forwarded-For"); from.IsLoopback() && len(passed) > 0 {
		all := strings.Split(passed[len(passed)-1], ",")
		if named, err := netip.ParseAddr(strings.TrimSpace(all[len(all)-1])); err == nil {
			from = named
		}
	}
	from = from.Unmap()
	if from.Is6() {
		// One home gets this many of them.
		if home, err := from.WithZone("").Prefix(64); err == nil {
			return home.String()
		}
	}
	return from.String()
}
