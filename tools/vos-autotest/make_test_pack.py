"""make_test_pack.py: writes VikingOS's TEST menu pack (tools/vos-autotest/menu-pack-test), used by run-autotest.ps1 -MenuPack.
Everything in it is generated here (flat colours, plain words, a sine tone): test-only, never shipped, no art steps needed.
Needs Pillow and ffmpeg (found on PATH, or the winget install). Run: python tools/vos-autotest/make_test_pack.py
"""
import glob, json, os, shutil, subprocess
from PIL import Image, ImageDraw, ImageFont

HERE = os.path.join(os.path.dirname(os.path.abspath(__file__)), "menu-pack-test")


def plate(name, size, colour, words, mode="RGB"):
    im = Image.new(mode, size, colour)
    d = ImageDraw.Draw(im)
    try:
        f = ImageFont.truetype("arialbd.ttf", size[1] // 8)
    except OSError:
        f = ImageFont.load_default()
    w = d.textbbox((0, 0), words, font=f)
    d.text(((size[0] - (w[2] - w[0])) / 2, (size[1] - (w[3] - w[1])) / 2), words, fill=(255, 255, 255, 255), font=f)
    path = os.path.join(HERE, name)
    if name.endswith(".jpg"):
        im.convert("RGB").save(path, "JPEG", quality=86)
    else:
        im.save(path)


def ffmpeg():
    found = shutil.which("ffmpeg")
    if found:
        return found
    hits = glob.glob(os.path.expandvars(r"%LOCALAPPDATA%\Microsoft\WinGet\Packages\Gyan.FFmpeg*\*\bin\ffmpeg.exe"))
    if not hits:
        raise SystemExit("ffmpeg not found")
    return hits[0]


def main():
    os.makedirs(HERE, exist_ok=True)
    plate("background.jpg", (1920, 1080), (24, 64, 40), "VOS TEST BACKGROUND")
    plate("loading.jpg", (1920, 1080), (70, 30, 80), "VOS TEST LOADING")
    plate("card.jpg", (1376, 768), (90, 50, 20), "VOS TEST CARD")
    plate("title.png", (1200, 300), (0, 0, 0, 0), "VOS TEST TITLE", mode="RGBA")
    subprocess.run([ffmpeg(), "-y", "-loglevel", "error", "-f", "lavfi", "-i", "sine=frequency=440:duration=4",
                    "-c:a", "libvorbis", "-q:a", "2", os.path.join(HERE, "music.ogg")], check=True)
    pack = {
        "apiVersion": 1, "name": "VOS test pack", "titleImage": "title.png", "background": "background.jpg",
        "loadingScreen": "loading.jpg", "music": "music.ogg",
        "hideButtons": ["credits", "merch", "changelog", "start"],   # "start" must be refused: Start Game is never hidden
        "splashCards": ["card.jpg"],
        # the replacement scene: Valheim's own pieces (one that does not exist, to be refused), and an asset bundle the rig copies in at
        # run time from TerroritySmellatory (a Unity 6000.0 bundle of animated guards; 12 MB, so never committed here)
        "scene": "scene.json", "sceneBundle": "guards.bundle", "sceneOffset": [0, 0, 0],
        "characterPoint": {"position": [3, 0, 3], "lookAt": [0, 1, 0]},
    }
    ring = []
    for i in range(8):   # a ring of wooden walls 6 m round the origin, open towards the camera
        import math
        a = math.radians(i * 45)
        if i == 4:
            continue
        ring.append({"prefab": "woodwall", "position": [round(6 * math.sin(a), 3), 0, round(6 * math.cos(a), 3)],
                     "rotation": [0, round(math.sin(a / 2), 5), 0, round(math.cos(a / 2), 5)]})
    scene = {"apiVersion": 1, "name": "VOS test scene",
             "camera": {"position": [0, 4, -14], "lookAt": [0, 1, 0]},
             "pieces": ring + [
                 {"prefab": "fire_pit", "position": [0, 0, 0], "rotation": [0, 0, 0, 1]},
                 {"prefab": "piece_groundtorch_wood", "position": [2.5, 0, -2], "rotation": [0, 0, 0, 1], "lit": False},
                 {"prefab": "vos_no_such_piece", "position": [0, 0, 3], "rotation": [0, 0, 0, 1]}]}
    open(os.path.join(HERE, "scene.json"), "w", encoding="utf-8", newline="\r\n").write(json.dumps(scene, indent=2) + "\n")
    open(os.path.join(HERE, "vikingos-menu.json"), "w", encoding="utf-8", newline="\r\n").write(json.dumps(pack, indent=2) + "\n")
    print("written", HERE)


if __name__ == "__main__":
    main()
