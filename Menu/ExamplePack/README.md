# VikingOS menu pack: the example

This folder is VikingOS's example of a **menu pack**: a modded server's own look for Valheim's start screens, made of files only.
It is **not used as it is**: its file is named `vikingos-menu.example.json`, and VikingOS only reads `vikingos-menu.json`.

To try it: copy this folder to `BepInEx/config/VikingOS/MenuPack/`, rename the file to `vikingos-menu.json`, and start the game.
You will see the card "Raven Iron Games" after VikingOS's own card, the words "Example: Modded Server" in place of Valheim's logo, no
merch-store or changelog buttons, and a campsite yard of 24 of Valheim's own build pieces behind the main menu and the character select
(`scene.json`; make your own in a world with the console command `vikingos_menuscene save`). VikingOS's API.md (section 5) lists every field.
