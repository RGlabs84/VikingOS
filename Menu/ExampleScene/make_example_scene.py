"""make_example_scene.py: writes VikingOS's EXAMPLE menu scene (Menu/ExampleScene/scene.json), the owner's answer "I build a small example
with Valheim's own pieces ... shown to you as pictures on a review page before it ships" (the scene-API page, 2026-12-13).
A campsite yard: a fire pit in the middle, benches and a chair round it, a workbench, chests and a cart beyond, torches at the corners, and
an arc of sharpened stakes behind; free-standing pieces only (nothing that has to snap to another piece), all of Valheim's own hammer pieces.
The owner approved its pictures on 2026-12-13 (Menu/PICKS.md): it ships as Menu/ExamplePack/scene.json, which this writes. A change to it
goes back through a review page before it ships. Run: python Menu/ExampleScene/make_example_scene.py
"""
import json, math, os

HERE = os.path.dirname(os.path.abspath(__file__))


def yaw(deg):
    r = math.radians(deg) / 2
    return [0, round(math.sin(r), 5), 0, round(math.cos(r), 5)]


def piece(prefab, x, z, facing=0, y=0.0, lit=None):
    p = {"prefab": prefab, "position": [round(x, 3), y, round(z, 3)], "rotation": yaw(facing)}
    if lit is False:
        p["lit"] = False
    return p


def main():
    pieces = [piece("fire_pit", 0, 0)]
    for a in (0, 120, 240):                                   # three benches round the fire, facing it
        r = math.radians(a)
        pieces.append(piece("piece_bench01", 3.2 * math.sin(r), 3.2 * math.cos(r), a + 180))
    pieces.append(piece("piece_chair", -2.4, -2.4, 45))
    pieces.append(piece("piece_workbench", 6.5, 2.0, 250))
    pieces.append(piece("piece_chest_wood", 6.0, -1.2, 270))
    pieces.append(piece("piece_chest_wood", 6.0, -2.6, 265))
    pieces.append(piece("Cart", -6.5, 3.0, 110))
    for x, z in ((-5, -5), (5, -5), (-5, 5), (5, 5)):           # a torch at each corner of the yard
        pieces.append(piece("piece_groundtorch_wood", x, z))
    for a in range(-70, 71, 14):                                # an arc of stakes behind the fire, away from the camera
        r = math.radians(a)
        pieces.append(piece("piece_sharpstakes", 9 * math.sin(r), 9 * math.cos(r), a))
    scene = {"apiVersion": 1, "name": "Example: a campsite yard",
             "camera": {"position": [0, 3.2, -11], "lookAt": [0, 1.0, 1.5]},
             "characterCamera": {"position": [1.2, 1.6, -4.2], "lookAt": [0.6, 1.1, -1.8]},
             "characterPoint": {"position": [0.6, 0, -1.8], "lookAt": [0.6, 0, -4]},
             "pieces": pieces}
    open(os.path.join(HERE, "..", "ExamplePack", "scene.json"), "w", encoding="utf-8", newline="\r\n").write(json.dumps(scene, indent=2) + "\n")
    print(len(pieces), "pieces written")


if __name__ == "__main__":
    main()
