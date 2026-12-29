#!/usr/bin/env python3
"""Makes the sounds of the game out of recordings that everybody may use: CC0, no name has to be given and they may be sold.

    game/Sounds/make.py          the sounds in game/Assets/Resources/Sounds, the music in game/Assets/Resources/Music, and the instruments of the trailer in game/out/instruments

The recordings are fetched once into game/out/recordings. Needs ffmpeg. SOURCES.md says where each one is from.
A second recording of the same sound is called StoneX-2.wav, and the game takes them in turns.
"""
import array, math, os, subprocess, sys, wave, zipfile
from concurrent.futures import ThreadPoolExecutor
from urllib.parse import quote

RATE = 44100
GAME = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
RAW = os.path.join(GAME, "out", "recordings")
FREESOUND = "https://cdn.freesound.org/previews/"
OPENGAMEART = "https://opengameart.org/sites/default/files/"
VCSL = "https://raw.githubusercontent.com/sgossner/VCSL/master/"
STRUCK = "Idiophones/Struck Idiophones/"
DRUMS = "Membranophones/Struck Membranophones/"

FILES = {
    "chalk.mp3": FREESOUND + "882/882704_17675683-hq.mp3",
    "blackboard.mp3": FREESOUND + "232/232420_2023214-hq.mp3",
    "tap.mp3": FREESOUND + "258/258092_1218676-hq.mp3",
    "eraser.mp3": FREESOUND + "760/760128_16400685-hq.mp3",
    "warp.mp3": FREESOUND + "453/453391_9159316-hq.mp3",
    "cymbal.mp3": FREESOUND + "774/774635_16682330-hq.mp3",
    "coins.mp3": FREESOUND + "232/232557_4200720-hq.mp3",
    "coin.mp3": FREESOUND + "847/847341_18549149-hq.mp3",
    "swish.zip": OPENGAMEART + "qubodup-timehitwind.zip",
    "contemplation.mp3": OPENGAMEART + "Contemplation.mp3",
    "casino.zip": OPENGAMEART + "kenney_casino-audio.zip",
    "glock_C5.wav": VCSL + STRUCK + "Glockenspiel/glock_medium_C5_01.wav",
    "glock_G5.wav": VCSL + STRUCK + "Glockenspiel/glock_medium_G5_01.wav",
}
# The numbers are the notes that are heard. The files are named an octave lower.
VIBES = {60: "C3", 67: "G3", 71: "B3", 74: "D4", 77: "F4", 81: "A4", 84: "C5", 88: "E5"}
for name in VIBES.values():
    FILES[f"soft_{name}.wav"] = VCSL + STRUCK + f"Vibraphone/Soft Mallets/Vibes_soft_{name}_v2_rr1_Main.wav"
    FILES[f"vibes_{name}.wav"] = VCSL + STRUCK + f"Vibraphone/Hard Mallets/Vibes_hard_{name}_v2_rr1_Main.wav"
MARIMBA = {48: "C2", 55: "G2", 65: "F3", 72: "C4", 79: "G4", 83: "B4", 89: "F5"}
for name in MARIMBA.values():
    FILES[f"marimba_{name}.wav"] = VCSL + STRUCK + f"Marimba/Marimba_hit_Outrigger_{name}_med_01.wav"
PIANO = {29: "F0", 33: "A0", 37: "C#1", 41: "F1", 45: "A1", 49: "C#2", 53: "F2"}
for name in PIANO.values():
    FILES[f"piano_{name}.wav"] = VCSL + "Chordophones/Zithers/Upright Piano, Knight/Sustains/" + f"Player_vl2_rr1_{name}.wav"
FILES.update({
    "kick.wav": VCSL + STRUCK + "Cajon/Cajon_hit1_fff_rr1.wav",
    "snare.wav": VCSL + DRUMS + "Snare Drum, Modern 1/Snare2_HitSN_v5_rr1_Mid.wav",
    "hat.wav": VCSL + STRUCK + "Hi-Hat Cymbal/HiHat_HitC_v2_rr1_Mid.wav",
    "shaker.wav": VCSL + STRUCK + "Shaker, Small/Mid_ShakerHighFaster_Down_rr1.wav",
    "tick.wav": VCSL + STRUCK + "Woodblock/wood_click_mp.wav",
    "boom.wav": VCSL + DRUMS + "Bass Drum 1/BDrumNew_hit_v7_rr1_Sum.wav",
    "rise.wav": VCSL + STRUCK + "Suspended Cymbal 1/susCymb1_cresc_2s.wav",
})


def fetch():
    os.makedirs(RAW, exist_ok=True)

    def one(item):
        path = os.path.join(RAW, item[0])
        if not os.path.exists(path):
            subprocess.run(["curl", "-sfL", "-m", "120", "-A", "Mozilla/5.0", quote(item[1], safe=":/'"), "-o", path + ".part"], check=True)
            os.rename(path + ".part", path)

    with ThreadPoolExecutor(6) as pool:
        list(pool.map(one, FILES.items()))
    for archive, inside in (("swish.zip", "qubodup-megaswosh1.wav"), ("casino.zip", "Audio/card-slide-2.ogg"), ("casino.zip", "Audio/card-place-1.ogg")):
        with zipfile.ZipFile(os.path.join(RAW, archive)) as files, open(os.path.join(RAW, os.path.basename(inside)), "wb") as out:
            out.write(files.read(inside))


def cut(name, start=0.0, seconds=None, filters="anull", up=0.0):
    """A part of a recording, one channel. up: so many semitones higher, and so much shorter."""
    speed = 2 ** (up / 12)
    # The speed is changed before the cut, so the seconds are those that are heard.
    chain = f"aresample={RATE},asetrate={RATE * speed:.3f},aresample={RATE},{filters}"
    if up == 0:
        chain = f"aresample={RATE},{filters}"
    command = ["ffmpeg", "-v", "error", "-ss", str(start), "-i", os.path.join(RAW, name), "-ac", "1", "-af", chain]
    if seconds:
        command += ["-t", str(seconds)]
    samples = array.array("f", subprocess.run(command + ["-ar", str(RATE), "-f", "f32le", "-"], capture_output=True, check=True).stdout)
    if not samples:
        sys.exit(f"nothing in {name} at {start}")
    return samples


def level(samples, peak=1.0):
    loudest = max(map(abs, samples))
    return array.array("f", (s * peak / loudest for s in samples))


def onset(samples):
    """Without the silence before the first sound."""
    loudest = max(map(abs, samples))
    first = next(i for i, s in enumerate(samples) if abs(s) > .04 * loudest)
    return samples[max(0, first - 60):]


def shape(samples, rise=.002, fall=.03):
    up, down, n = max(1, int(rise * RATE)), max(1, int(fall * RATE)), len(samples)
    return array.array("f", (s * min(1, i / up, (n - 1 - i) / down) for i, s in enumerate(samples)))


def ring(samples, seconds, dies):
    """The beginning of a long note, dying away faster than it does."""
    n = min(len(samples), int(seconds * RATE))
    return shape(array.array("f", (samples[i] * math.exp(-i / RATE / dies) for i in range(n))), .001, .06)


def mix(peak, *parts, drive=0.0):
    """Lays (at, gain, samples) over each other. drive: how much the loudest moments are bent, so that the quiet ones are heard."""
    whole = array.array("f", bytes(4 * max(int(at * RATE) + len(s) for at, _, s in parts)))
    for at, gain, samples in parts:
        first = int(at * RATE)
        for i, s in enumerate(samples):
            whole[first + i] += gain * s
    whole = level(whole)
    if drive:
        whole = array.array("f", (math.tanh(drive * s) for s in whole))
    return level(shape(whole, .0015, .008), peak)


def as_loud(samples, loud):
    """The recordings of one sound have to be equally loud on average, or one of them sticks out."""
    gain = loud / math.sqrt(sum(s * s for s in samples) / len(samples))
    return array.array("f", (s * gain for s in samples))


def write(path, samples):
    with wave.open(path, "wb") as file:
        file.setnchannels(1)
        file.setsampwidth(2)
        file.setframerate(RATE)
        file.writeframes(array.array("h", (round(32767 * max(-1, min(1, s))) for s in samples)).tobytes())


def vibes(note, seconds, dies, kind="soft"):
    near = min(VIBES, key=lambda have: abs(have - note))
    return ring(level(onset(cut(f"{kind}_{VIBES[near]}.wav", up=note - near))), seconds, dies)


def bell(note, seconds, dies):
    # They sound C6 and G6, an eighth of a semitone sharp.
    name, have = ("glock_C5.wav", 84.125) if note < 88 else ("glock_G5.wav", 91.125)
    return ring(level(onset(cut(name, up=note - have))), seconds, dies)


CHALK = "highpass=f=110,lowpass=f=11000"


def stroke(start, seconds, fall=.05):
    """From the moment the chalk touches the board."""
    return shape(level(onset(cut("chalk.mp3", start, seconds + .06, CHALK))[: int(seconds * RATE)]), .001, fall)


def sounds():
    made = {}
    # Two quick strokes that cross. What touches the board first is the tap of the chalk.
    for i, (first, second) in enumerate(((2.25, 3.21), (3.67, 6.95), (6.43, 9.52))):
        made["StoneX" + ("" if i == 0 else f"-{i + 1}")] = as_loud(mix(.5, (0, .85, stroke(first, .13)), (.14, 1, stroke(second, .17)), drive=2.6), .12)
    # One long one, all the way round.
    for i, start in enumerate((4.47, 10.28, 14.08)):
        made["StoneO" + ("" if i == 0 else f"-{i + 1}")] = as_loud(mix(.5, (0, 1, stroke(start, .32, .12)), drive=4), .11)

    # Back in time: a cymbal played backwards over a deep warp. It grows for 1.7 seconds, as long as the tunnel is seen.
    back = cut("cymbal.mp3", 1.16, 1.74, "highpass=f=200")
    made["Travel"] = mix(.5, (0, 1, shape(level(back), .25, .05)), (0, .55, shape(level(cut("warp.mp3", 0, 1.78, "highpass=f=45,lowpass=f=1800")), .5, .25)))
    # There: a gust, and two bells a fifth apart for the new timeline.
    made["Timeline"] = mix(.6, (0, 1, shape(level(onset(cut("qubodup-megaswosh1.wav"))), .004, .15)), (.06, .4, bell(84, .9, .3)), (.12, .35, bell(91, .9, .3)), drive=1.8)

    made["Card"] = mix(.45, (0, 1, shape(level(onset(cut("card-slide-2.ogg", 0, .3))), .002, .1)), (.13, .8, shape(level(onset(cut("card-place-1.ogg"))[: int(.2 * RATE)]), .001, .1)), drive=1.8)
    made["Erase"] = mix(.4, (0, 1, shape(level(onset(cut("eraser.mp3", .14, .62, "highpass=f=150"))), .004, .2)), drive=3)
    # Knuckles on the blackboard, twice.
    first, second = (shape(level(onset(cut("blackboard.mp3", at, .24, "highpass=f=70,lowpass=f=5000"))), .001, .1) for at in (1.99, 2.27))
    made["Alert"] = mix(.6, (0, .9, first), (.17, 1, second), drive=1.8)
    made["Press"] = mix(.25, (0, 1, shape(level(onset(cut("tap.mp3", filters="highpass=f=150"))), .001, .03)), drive=1.5)

    for i, note in enumerate((72, 74, 76, 79, 81)):
        made[f"Note{i + 1}"] = mix(.45, (0, 1, vibes(note, .55, .2, "vibes")), (0, .25, bell(note + 12, .4, .1)))
    made["Win"] = mix(.55, *((.055 * i, 1, vibes(note, 1.5, .5, "vibes")) for i, note in enumerate((60, 67, 72, 76, 79, 84))),
                      (.33, .45, bell(88, 1.2, .35)), (.4, .35, bell(91, 1.1, .35)))
    made["Lose"] = mix(.4, (0, 1, vibes(64, .8, .3)), (.24, 1, vibes(60, 1, .35)), (.24, .5, vibes(57, 1, .35)))

    made["Coin"] = mix(.32, (0, 1, bell(88, .3, .07)), (0, .3, shape(level(onset(cut("coin.mp3", filters="highpass=f=2500"))), .001, .06)))
    made["Purchase"] = mix(.4, (0, .8, shape(level(onset(cut("coins.mp3", filters="highpass=f=400"))[: int(.5 * RATE)]), .001, .2)), (.02, .6, bell(84, .4, .1)), (.12, .7, bell(91, .5, .14)))

    folder = os.path.join(GAME, "Assets", "Resources", "Sounds")
    os.makedirs(folder, exist_ok=True)
    for name, samples in made.items():
        write(os.path.join(folder, name + ".wav"), samples)
        loud = math.sqrt(sum(s * s for s in samples) / len(samples))
        print(f"{name:10} {1000 * len(samples) // RATE:5} ms  peak {max(map(abs, samples)):.2f}  rms {loud:.3f}")


def instruments():
    """One note each, cut to its beginning and as loud as the others. The number in the name is the note it sounds."""
    folder = os.path.join(GAME, "out", "instruments")
    os.makedirs(folder, exist_ok=True)

    def keep(name, source, seconds, filters="anull", start=0.0):
        samples = onset(cut(source, start, None, filters))[: int(seconds * RATE)]
        write(os.path.join(folder, name + ".wav"), level(shape(samples, .0005, .1), .98))

    jobs = [(f"vibes-{note}", f"vibes_{name}.wav", 3) for note, name in VIBES.items()]
    jobs += [(f"marimba-{note}", f"marimba_{name}.wav", 1.6) for note, name in MARIMBA.items()]
    jobs += [(f"piano-{note}", f"piano_{name}.wav", 3) for note, name in PIANO.items()]
    jobs += [("kick", "kick.wav", .4), ("snare", "snare.wav", .35), ("hat", "hat.wav", .2, "highpass=f=400"), ("shaker", "shaker.wav", .15, "highpass=f=800"),
             ("tick", "tick.wav", .2), ("boom", "boom.wav", 2.5)]
    with ThreadPoolExecutor(6) as pool:
        list(pool.map(lambda job: keep(*job), jobs))
    # The end of this one counts: the cymbal has to be loudest when the next scene begins.
    write(os.path.join(folder, "rise.wav"), level(cut("rise.wav"), .98))


def music():
    """
    The piece stops at once, so its last four seconds go over into its first four, and it begins where those end: played again
    and again it has no seam. At -23 LUFS, the same as every other piece that was tried.
    Without loss, because ffmpeg's own Vorbis breaks the seam. Unity makes it small for the app.
    """
    folder = os.path.join(GAME, "Assets", "Resources", "Music")
    os.makedirs(folder, exist_ok=True)
    loop = "asplit[a][b];[a]atrim=4,asetpts=PTS-STARTPTS[rest];[b]atrim=0:4[first];[rest][first]acrossfade=d=4:c1=qsin:c2=qsin,volume=3.8dB"
    subprocess.run(["ffmpeg", "-v", "error", "-y", "-i", os.path.join(RAW, "contemplation.mp3"), "-filter_complex", loop, "-map_metadata", "-1",
                    "-sample_fmt", "s16", "-compression_level", "12", os.path.join(folder, "Contemplation.flac")], check=True)


if __name__ == "__main__":
    fetch()
    sounds()
    music()
    instruments()
