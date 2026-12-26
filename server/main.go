// The server where two apps of Caro 5D meet. See docs/superpowers/specs/2026-12-26-online-design.md.
package main

import (
	"flag"
	"log"
	"net/http"
	"time"
)

func main() {
	listen := flag.String("listen", "127.0.0.1:8791", "address and port. To the internet only behind something that speaks HTTPS")
	data := flag.String("data", "rooms", "folder with one file for each room")
	turn := flag.Duration("turn", 2*time.Minute, "time for a turn against a stranger")
	flag.Parse()

	s, err := newServer(*data, *turn, time.Now)
	if err != nil {
		log.Fatal(err)
	}
	go func() {
		for range time.Tick(time.Second) {
			s.sweep()
		}
	}()
	log.Printf("%d rooms, listening on %s", len(s.rooms), *listen)
	web := &http.Server{Addr: *listen, Handler: s.handler(), ReadHeaderTimeout: 10 * time.Second, IdleTimeout: 2 * time.Minute, MaxHeaderBytes: 8 << 10}
	log.Fatal(web.ListenAndServe())
}
