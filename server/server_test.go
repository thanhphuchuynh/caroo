package main

import (
	"crypto/rand"
	"fmt"
	"io"
	"net/http"
	"net/http/httptest"
	"os"
	"path/filepath"
	"regexp"
	"strings"
	"sync"
	"testing"
	"time"
)

// world is a server whose clock only moves when the test says so.
type world struct {
	t      *testing.T
	dir    string
	server *server
	http   *httptest.Server
	mu     sync.Mutex
	time   time.Time
}

func newWorld(t *testing.T) *world {
	w := &world{t: t, dir: t.TempDir(), time: time.Now()}
	w.open()
	t.Cleanup(func() { w.http.Close() })
	return w
}

func (w *world) open() {
	s, err := newServer(w.dir, 120*time.Second, func() time.Time { w.mu.Lock(); defer w.mu.Unlock(); return w.time })
	if err != nil {
		w.t.Fatal(err)
	}
	s.wait = 60 * time.Millisecond
	w.server, w.http = s, httptest.NewServer(s.handler())
}

func (w *world) reopen() {
	w.http.Close()
	w.open()
}

func (w *world) pass(d time.Duration) {
	w.mu.Lock()
	w.time = w.time.Add(d)
	w.mu.Unlock()
	w.server.sweep()
}

type player struct {
	w           *world
	code, token string
	seat        int
	from        string // the address that a proxy in front of the server names
}

func (w *world) ask(method, path, token, from, body string) (int, string, http.Header) {
	w.t.Helper()
	request, _ := http.NewRequest(method, w.http.URL+path, strings.NewReader(body))
	if token != "" {
		request.Header.Set("Authorization", "Bearer "+token)
	}
	if from != "" {
		request.Header.Set("X-Forwarded-For", from)
	}
	answer, err := http.DefaultClient.Do(request)
	if err != nil {
		w.t.Fatal(err)
	}
	defer answer.Body.Close()
	text, _ := io.ReadAll(answer.Body)
	return answer.StatusCode, strings.TrimSpace(string(text)), answer.Header
}

func (w *world) must(status int, text string, method, path, token, body string) string {
	w.t.Helper()
	gotStatus, got, _ := w.ask(method, path, token, "", body)
	if gotStatus != status || (text != "" && got != text) {
		w.t.Fatalf("%s %s %q: got %d %q, want %d %q", method, path, body, gotStatus, got, status, text)
	}
	return got
}

func (w *world) make(kind string) *player {
	w.t.Helper()
	token := rand.Text()
	return &player{w: w, code: w.must(200, "", "POST", "/rooms", "", "1 "+kind+" "+token), token: token}
}

func (w *world) join(code string) *player {
	w.t.Helper()
	token := rand.Text()
	w.must(200, "", "POST", "/rooms/"+code+"/join", "", "1 "+token)
	return &player{w: w, code: code, token: token, seat: 1}
}

func (w *world) find(version string) *player {
	w.t.Helper()
	token := rand.Text()
	code, seat, _ := strings.Cut(w.must(200, "", "POST", "/find", "", version+" "+token), " ")
	return &player{w: w, code: code, token: token, seat: map[string]int{"0": 0, "1": 1}[seat]}
}

// anybody is a secret that nobody used yet.
func anybody() string { return " " + rand.Text() }

func (p *player) read(from int) []string {
	p.w.t.Helper()
	text := p.w.must(200, "", "GET", fmt.Sprintf("/rooms/%s?from=%d", p.code, from), p.token, "")
	if text == "" {
		return nil
	}
	return strings.Split(text, "\n")
}

func (p *player) says(status int, word, line string) {
	p.w.t.Helper()
	p.w.must(status, word, "POST", "/rooms/"+p.code, p.token, line)
}

func (p *player) headers() http.Header {
	_, _, headers := p.w.ask("GET", "/rooms/"+p.code+"?from=0", p.token, "", "")
	return headers
}

// friends gives the two players of a new room, the one with X first.
func (w *world) friends() (x, o *player) {
	w.t.Helper()
	a := w.make("full")
	return sorted(a, w.join(a.code))
}

func sorted(a, b *player) (x, o *player) {
	lines := a.read(0)
	if strings.HasSuffix(lines[len(lines)-1], fmt.Sprint(" ", a.seat)) {
		return a, b
	}
	return b, a
}

func (w *world) expect(p *player, want ...string) {
	w.t.Helper()
	got := p.read(0)
	if len(got) < 1 || strings.Join(got[1:], "|") != strings.Join(want, "|") {
		w.t.Fatalf("after the first game line: %q, want %q", got, want)
	}
}

func TestFriendGame(t *testing.T) {
	w := newWorld(t)
	a := w.make("first")
	if away, ok := a.headers()["X-Away"]; ok {
		t.Fatalf("nobody else is there, and away for %q", away)
	}
	if !regexp.MustCompile("^[A-HJKMNP-Z2-9]{6}$").MatchString(a.code) {
		t.Fatalf("code %q", a.code)
	}
	if lines := a.read(0); lines != nil {
		t.Fatalf("alone in the room: %q", lines)
	}
	b := w.join(strings.ToLower(a.code))
	b.code = a.code
	if lines := a.read(0); len(lines) != 1 || !regexp.MustCompile(`^game 1 first \d+ [01]$`).MatchString(lines[0]) {
		t.Fatalf("with two in the room: %q", lines)
	}
	x, o := sorted(a, b)
	x.says(200, "", "turn 1 0 0 0 0")
	o.says(200, "", "turn 2 0 1 1 1")
	x.says(200, "", "last 3 0 2 1 0, 1 2 1 0")
	w.expect(x, "turn 1 0 0 0 0", "turn 2 0 1 1 1", "last 3 0 2 1 0, 1 2 1 0")
	if lines := o.read(3); len(lines) != 1 || lines[0] != "last 3 0 2 1 0, 1 2 1 0" {
		t.Fatalf("from the third line: %q", lines)
	}
}

func TestTurnOrder(t *testing.T) {
	w := newWorld(t)
	x, o := w.friends()
	o.says(409, "turn", "turn 1 0 0 0 0")
	x.says(409, "turn", "turn 2 0 0 0 0")
	x.says(409, "turn", "turn 0 0 0 0 0")
	x.says(200, "", "turn 1 0 0 0 0")
	x.says(409, "turn", "turn 2 0 1 0 1")
	x.says(409, "turn", "turn 1 0 0 1 1")
	o.says(200, "", "last 2 0 1 0 1")
	x.says(409, "over", "turn 3 0 2 0 2")
	for _, broken := range []string{"", "turn", "turn 3", "turn x 0 0 0 0", "hello", "turn 3 a\nturn 4 b", "turn 3 \x01", "resign now", "game 2 full 1 0", "timeout 1", "turn +3 0 2 0 2"} {
		x.says(400, "bad", broken)
	}
	alone := w.make("full")
	alone.says(409, "turn", "turn 1 0 0 0 0")
}

func TestSameTurnTwice(t *testing.T) {
	w := newWorld(t)
	x, o := w.friends()
	x.says(200, "", "turn 1 0 0 0 0")
	x.says(200, "", "turn 1 0 0 0 0")
	o.says(200, "", "last 2 0 1 0 1")
	x.says(200, "", "turn 1 0 0 0 0")
	o.says(200, "", "last 2 0 1 0 1")
	x.says(409, "turn", "last 2 0 1 0 1")
	w.expect(x, "turn 1 0 0 0 0", "last 2 0 1 0 1")
}

// The answer that opens a room can be lost on the way. Whoever asks again gets the same seat, and it is no new room.
func TestAskingAgainForASeat(t *testing.T) {
	w := newWorld(t)
	w.server.newRooms = 1
	a := w.make("full")
	w.must(200, a.code, "POST", "/rooms", "", "1 full "+a.token)
	b := w.join(a.code)
	w.must(200, "", "POST", "/rooms/"+a.code+"/join", "", "1 "+b.token)
	w.expect(b)
	w.pass(time.Minute)
	c := w.find("1")
	w.must(200, c.code+" 0", "POST", "/find", "", "1 "+c.token)
	w.pass(time.Minute)
	c.read(0)
	d := w.find("1")
	w.must(200, c.code+" 1", "POST", "/find", "", "1 "+d.token)
	w.expect(d)
}

func TestThirdPlayer(t *testing.T) {
	w := newWorld(t)
	x, _ := w.friends()
	w.must(409, "full", "POST", "/rooms/"+x.code+"/join", "", "1"+anybody())
	w.must(404, "no-room", "POST", "/rooms/ABCDEF/join", "", "1"+anybody())
	w.must(403, "seat", "GET", "/rooms/"+x.code+"?from=0", "", "")
	w.must(403, "seat", "GET", "/rooms/"+x.code+"?from=0", "wrong", "")
	w.must(403, "seat", "POST", "/rooms/"+x.code, "wrong", "resign")
	w.must(404, "no-room", "GET", "/rooms/ABCDEF?from=0", x.token, "")
	w.must(404, "no-room", "GET", "/rooms/..%2Fsecret?from=0", x.token, "")
	w.must(400, "from", "GET", "/rooms/"+x.code+"?from=2", x.token, "")
	w.must(400, "from", "GET", "/rooms/"+x.code+"?from=-1", x.token, "")
}

func TestVersion(t *testing.T) {
	w := newWorld(t)
	a := w.make("full")
	w.must(409, "version", "POST", "/rooms/"+a.code+"/join", "", "2"+anybody())
	w.join(a.code)
	for _, broken := range []string{"", "1", "1 other", "x full", "1 full more", "-1 full"} {
		w.must(400, "bad", "POST", "/rooms", "", broken+anybody())
	}
	w.must(400, "bad", "POST", "/find", "", "x"+anybody())
	for _, secret := range []string{"", " ", " short", " " + strings.Repeat("a", 65), anybody() + "\nseat x", anybody() + anybody()} {
		w.must(400, "bad", "POST", "/rooms", "", "1 full"+secret)
		w.must(400, "bad", "POST", "/find", "", "1"+secret)
		w.must(400, "bad", "POST", "/rooms/"+a.code+"/join", "", "1"+secret)
	}
}

func TestWaitingRead(t *testing.T) {
	w := newWorld(t)
	x, o := w.friends()
	begin := time.Now()
	if lines := o.read(1); lines != nil || time.Since(begin) < w.server.wait {
		t.Fatalf("%q after %v", lines, time.Since(begin))
	}
	w.server.wait = 10 * time.Second
	heard := make(chan []string)
	go func() { heard <- o.read(1) }()
	for w.askingIn(x.code) == 0 {
		time.Sleep(time.Millisecond)
	}
	x.says(200, "", "turn 1 0 0 0 0")
	if lines := <-heard; len(lines) != 1 || lines[0] != "turn 1 0 0 0 0" {
		t.Fatalf("heard %q", lines)
	}
}

func (w *world) askingIn(code string) int {
	w.server.mu.Lock()
	defer w.server.mu.Unlock()
	r := w.server.rooms[code]
	return r.asking[0] + r.asking[1]
}

func TestAgain(t *testing.T) {
	w := newWorld(t)
	x, o := w.friends()
	x.says(409, "going-on", "again")
	x.says(409, "going-on", "left")
	x.says(200, "", "last 1 0 0 0 0")
	x.says(200, "", "again")
	x.says(200, "", "again")
	if lines := x.read(2); len(lines) != 1 || lines[0] != fmt.Sprint("again ", x.seat) {
		t.Fatalf("one wants another game: %q", lines)
	}
	o.says(200, "", "again")
	lines := x.read(4)
	if len(lines) != 1 || !regexp.MustCompile(fmt.Sprintf(`^game 2 full \d+ %d$`, o.seat)).MatchString(lines[0]) {
		t.Fatalf("the sides are not swapped: %q", lines)
	}
	x.says(409, "turn", "turn 1 0 0 0 0")
	o.says(200, "", "turn 1 0 0 0 0")
	x.says(200, "", "last 2 0 1 0 1")
	o.says(200, "", "left")
	o.says(200, "", "left")
	x.says(409, "left", "again")
}

func TestResignAndStop(t *testing.T) {
	for _, word := range []string{"resign", "stop"} {
		w := newWorld(t)
		x, o := w.friends()
		x.says(200, "", "turn 1 0 0 0 0")
		x.says(200, "", word)
		x.says(200, "", word)
		o.says(409, "over", "turn 2 0 1 0 1")
		o.says(409, "over", "resign")
		w.expect(o, "turn 1 0 0 0 0", fmt.Sprint(word, " ", x.seat))
		alone := w.make("full")
		alone.says(409, "over", word)
		alone.says(200, "", "left")
		w.must(404, "no-room", "POST", "/rooms/"+alone.code+"/join", "", "1"+anybody())
	}
}

func TestClock(t *testing.T) {
	w := newWorld(t)
	x, o := sorted(w.strangers())
	if left := x.headers().Get("X-Left"); left != "135" {
		t.Fatalf("the first turn has %q seconds", left)
	}
	w.pass(130 * time.Second)
	x.says(200, "", "turn 1 0 0 0 0")
	if left := x.headers().Get("X-Left"); left != "120" {
		t.Fatalf("the second turn has %q seconds", left)
	}
	w.pass(121 * time.Second) // inside the grace for a slow connection
	if left := x.headers().Get("X-Left"); left != "0" {
		t.Fatalf("after the time: %q seconds", left)
	}
	w.pass(5 * time.Second)
	o.says(409, "over", "turn 2 0 1 0 1")
	w.expect(x, "turn 1 0 0 0 0", fmt.Sprint("timeout ", o.seat))
	if left := x.headers().Get("X-Left"); left != "" {
		t.Fatalf("a clock runs after the end: %q", left)
	}

	x, _ = w.friends()
	if left := x.headers().Get("X-Left"); left != "" {
		t.Fatalf("a clock runs between friends: %q", left)
	}
	w.pass(100 * time.Hour)
	x.says(200, "", "turn 1 0 0 0 0")
}

// strangers gives two players who found each other.
func (w *world) strangers() (a, b *player) {
	w.t.Helper()
	a, b = w.find("1"), w.find("1")
	if a.code != b.code || a.seat != 0 || b.seat != 1 {
		w.t.Fatalf("%v and %v did not meet", a, b)
	}
	return a, b
}

func TestAway(t *testing.T) {
	w := newWorld(t)
	x, o := w.friends()
	o.read(0)
	w.pass(50 * time.Second)
	if away := x.headers().Get("X-Away"); away != "50" {
		t.Fatalf("away for %q", away)
	}
	o.says(409, "turn", "turn 1 0 0 0 0")
	if away := x.headers().Get("X-Away"); away != "0" {
		t.Fatalf("back, and away for %q", away)
	}

	// Whoever waits for a line is there, however long it takes.
	w.server.wait = 10 * time.Second
	done := make(chan []string)
	go func() { done <- o.read(1) }()
	for w.askingIn(x.code) == 0 {
		time.Sleep(time.Millisecond)
	}
	w.pass(50 * time.Second)
	if away := x.headers().Get("X-Away"); away != "0" {
		t.Fatalf("waits for a line, and away for %q", away)
	}
	x.says(200, "", "turn 1 0 0 0 0")
	<-done
}

func TestFind(t *testing.T) {
	w := newWorld(t)
	a := w.find("1")
	other := w.find("2")
	if other.code == a.code || other.seat != 0 {
		t.Fatal("two versions met")
	}
	if b := w.find("1"); b.code != a.code || b.seat != 1 {
		t.Fatal("they did not meet")
	}
	if lines := a.read(0); len(lines) != 1 || !strings.HasPrefix(lines[0], "game 1 full ") {
		t.Fatalf("%q", lines)
	}

	gone := w.find("1")
	w.pass(11 * time.Second)
	if c := w.find("1"); c.code == gone.code {
		t.Fatal("met somebody who stopped asking")
	}
	// Nobody joins a search with its code.
	w.must(404, "no-room", "POST", "/rooms/"+other.code+"/join", "", "2"+anybody())
}

func TestFindTogether(t *testing.T) {
	w := newWorld(t)
	w.server.newRooms = 1000
	var all sync.WaitGroup
	seats := make([]int, 40)
	for i := range seats {
		all.Go(func() { seats[i] = w.find("1").seat })
	}
	all.Wait()
	sum := 0
	for _, seat := range seats {
		sum += seat
	}
	if sum != 20 {
		t.Fatalf("%d of 40 found somebody who waits", sum)
	}
}

func TestRestart(t *testing.T) {
	w := newWorld(t)
	x, o := w.friends()
	x.says(200, "", "turn 1 0 0 0 0")
	waiting := w.make("first")
	search := w.find("1")
	file := filepath.Join(w.dir, x.code)
	f, _ := os.OpenFile(file, os.O_APPEND|os.O_WRONLY, 0)
	f.WriteString("> turn 2 0 1") // the power went away in the middle of a line
	f.Close()

	w.reopen()
	w.expect(o, "turn 1 0 0 0 0")
	o.says(200, "", "turn 2 0 1 0 1")
	x.says(200, "", "last 3 0 2 0 2")
	x.says(200, "", "again")
	w.reopen()
	w.expect(o, "turn 1 0 0 0 0", "turn 2 0 1 0 1", "last 3 0 2 0 2", fmt.Sprint("again ", x.seat))
	o.says(200, "", "again")
	if lines := x.read(6); len(lines) != 1 || !strings.HasPrefix(lines[0], "game 2 full ") {
		t.Fatalf("%q", lines)
	}
	w.join(waiting.code)
	w.must(404, "no-room", "GET", "/rooms/"+search.code+"?from=0", search.token, "")

	x, _ = sorted(w.strangers())
	w.reopen()
	if left := x.headers().Get("X-Left"); left != "135" {
		t.Fatalf("after a restart %q seconds are left", left)
	}
}

func TestSweep(t *testing.T) {
	w := newWorld(t)
	x, o := w.friends()
	w.pass(6 * 24 * time.Hour)
	x.says(200, "", "last 1 0 0 0 0")
	w.pass(6 * 24 * time.Hour)
	x.read(0)
	w.pass(25 * time.Hour)
	w.must(404, "no-room", "GET", "/rooms/"+x.code+"?from=0", x.token, "")

	search := w.find("1")
	w.pass(61 * time.Second)
	w.must(404, "no-room", "GET", "/rooms/"+search.code+"?from=0", search.token, "")

	x, o = w.friends()
	x.says(200, "", "resign")
	x.says(200, "", "left")
	o.says(200, "", "left")
	w.must(404, "no-room", "GET", "/rooms/"+x.code+"?from=0", x.token, "")
	if files, _ := os.ReadDir(w.dir); len(files) != 0 {
		t.Fatalf("%d files are left", len(files))
	}
}

func TestLimits(t *testing.T) {
	w := newWorld(t)
	x, o := w.friends()
	x.says(413, "bad", "turn 1 "+strings.Repeat("0 ", 3000))
	x.says(400, "bad", "turn 1 "+strings.Repeat("0 ", 300))

	from := func(address, method, path, body string, want int) {
		t.Helper()
		if status, text, _ := w.ask(method, path, "", address, body); status != want {
			t.Fatalf("%s from %s: %d %q, want %d", path, address, status, text, want)
		}
	}
	for range 10 {
		from("1.1.1.1", "POST", "/rooms", "1 full"+anybody(), 200)
	}
	from("1.1.1.1", "POST", "/rooms", "1 full"+anybody(), 429)
	from("1.1.1.1", "POST", "/find", "1"+anybody(), 429)
	// Only the last address was written by the proxy. The ones before it can be anything.
	from("2.2.2.2, 1.1.1.1", "POST", "/rooms", "1 full"+anybody(), 429)
	from("2.2.2.2", "POST", "/rooms", "1 full"+anybody(), 200)
	for i := range 11 {
		// One home has very many addresses of the new kind.
		from(fmt.Sprintf("2001:db8:0:1::%d", i), "POST", "/find", "1"+anybody(), map[bool]int{true: 200, false: 429}[i < 10])
	}
	for range 30 {
		from("3.3.3.3", "POST", "/rooms/ABCDEF/join", "1"+anybody(), 404)
	}
	from("3.3.3.3", "GET", "/rooms/ABCDEF?from=0", "", 429)
	w.pass(61 * time.Second)
	from("1.1.1.1", "POST", "/rooms", "1 full"+anybody(), 200)
	from("3.3.3.3", "POST", "/rooms/ABCDEF/join", "1"+anybody(), 404)

	w.server.mostRooms = len(w.server.rooms)
	from("4.4.4.4", "POST", "/rooms", "1 full"+anybody(), 429)

	w.server.mostLines = 3
	x.says(200, "", "turn 1 0 0 0 0")
	o.says(200, "", "last 2 0 1 0 1")
	o.says(409, "full", "again")
	o.says(200, "", "left")
}
