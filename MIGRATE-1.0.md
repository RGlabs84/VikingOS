# VikingOS (BarrkUI) — Valheim 1.0.7 migration audit

> **Verified 2026-09-11 on Valheim 1.0.12 (client build 25253764 / server build 25253791, network version 40) - VikingOS 0.9.9, no change.**
> The 1.0.7 -> 1.0.12 delta is confined to `assembly_valheim` (37 types, 55 body changes, 5 private methods added,
> 1 private method removed, 6 fields added, `PlayerProfile.s_bypassCheatChecks` field -> property,
> `Version.c_networkVersion` 39 -> 40; `assembly_utils`, `assembly_guiutils`, `gui_framework` and `Splatform` are
> IL-identical - `MigrationStation/diffs/client_assembly_valheim_1.0.7_to_1.0.12.md` and the decompile diffs).
> Nothing VikingOS binds to changed shape, and no method it transpiles changed at all. **Not bumped, not rebuilt,
> csproj untouched**: the staged DLL is the 2026-09-09 build (md5 `4e967221ed80b99c9870de336a850ddb`, identical in
> `bin/Release/net48/`, `HexiumDist/plugins/` and the testbed).
>
> **Touchpoints** (line numbers from the 1.0.12 client decompile `libs-Tools/1.0/DECOMPILED/assembly_valheim.decompiled.cs`;
> every verdict was cross-checked against the asmdiff's complete changed-member list. The only body-changed methods
> VikingOS touches at all are `Terminal.InitTerminal`, `ZNet.RPC_PeerInfo` and `ZNet.ListContainsId`, plus two
> callees it reaches indirectly, `Inventory.AddItem`/`Changed` and `ItemDrop.SaveToZDO`):
> - **Transpilers** (`Chat/ChatMessagePatch.cs:116-134`): `Terminal.AddString(PlatformUserID,...)` 45933 still has exactly
>   one `ToUpper()` (45940) and one `ToLowerInvariant()` (45944); `Terminal.AddString(string title,...)` 45995
>   (46002 / 46006); `Chat.AddInworldText` 41873 (41895 / 41899). None of the three is in the IL diff (`Chat` changed
>   only `isAllowedCommand`, `Terminal` only `InitTerminal` plus 8 compiler-local renames). Boot on 1.0.12 with debug
>   logging: `removed 2 case-forcing calls as expected` for all three. **Unaffected.**
> - **Other Harmony targets**, all present with the 1.0.7 shape and none in the delta: `Chat.OnNewChatMessage` 41775,
>   `Chat.SendText` 41975, `Chat.Awake` 41622 (four patch classes), `Chat.InputText` 41947, `Chat.HasFocus` 41667,
>   `GameCamera.UpdateMouseCapture`, `ZNet.Awake` 79298, `ZNet.Shutdown` 79614, `ZRoutedRpc.RouteRPC` 83826 /
>   `HandleRoutedRPC` 83875, `Player.SetLocalPlayer` 10105, `Game.Logout` 100561,
>   `Hud.Set{Health,Stamina,Adrenaline,Eitr}BarSize` 48297/48306/48313/48320, `InventoryGui.Awake` 50163,
>   `InventoryGui.OnDropOutside` 50652. **Unaffected.** (`InventoryGui`'s two changed methods, `DoCrafting` and
>   `UpdateAchievementsList`, are neither patched nor themed; `PanelTheme`/`PanelFrame` never touch the achievements list.)
> - **`Terminal.InitTerminal` 43297** (`Chat/EmoteLibrary.cs:192`, postfix registering `vikingos_emotereload` /
>   `vikingos_emotes`): body changed (the new vanilla `yesiuseddevcommandsbutiwantmyachievementsanyway` command,
>   10453 -> 10544 IL tokens), signature unchanged; a postfix is indifferent to the body. Boot: `SessionPatch - patched`,
>   `Emotes - library registered`. **Unaffected.**
> - **Console commands** (`Diagnostics.cs:127/170/217/242/259`, `Chat/EmoteLibrary.cs:201/209`): the five Diagnostics
>   commands pass three positional args, the two emote commands add `isCheat:false, isNetwork:false, onlyServer:false`,
>   so all seven bind with `hideBehindDevCommands=false`, `isSecret=false`, `remoteCommand=false`, `onlyAdmin=false`.
>   The ctor (43112) is byte-for-byte the 1.0.7 one (43092). The rewritten `ConsoleCommand.IsValid` 43203 /
>   `ShowCommand` 43190 / `Chat.isAllowedCommand` 41938 changed only the treatment of `HideBehindDevCommands`, which is
>   false here: the seven commands stay listed and executable without devcommands exactly as on 1.0.7. Boot:
>   `Console command - ... registered`. **Unaffected.** (The new 1.0.12 semantic - `hideBehindDevCommands:true` now
>   means executable-but-unlisted - does not apply; VikingOS registers nothing with that flag.)
> - **ServerSync** (`libs-Tools/ServerSync.cs`, compiled in): prefix/postfix on `ZNet.RPC_PeerInfo`, whose body changed
>   only by the inlined network-version literal 39u -> 40u (576 -> 576 IL tokens, client ildiff line 785); the patches
>   read the socket and ServerSync's own mod-version package, never the game's network version.
>   `ZNet.OnNewConnection/Awake/Shutdown/Disconnect`, `ZRpc.HandlePackage`, `FejdStartup.ShowConnectError`,
>   `ConfigEntryBase.Get/SetSerializedValue`: not in the delta. Boot: `Registered 'wubarrk.VikingOS ConfigSync' RPC`.
>   **Unaffected.**
> - **`ZNet.ListContainsId` 80351** (reflected by ServerSync lines 264/349/886 for the config-lock admin exemption;
>   called directly by `libs-Tools/SharedNet/BlobLibrary.cs:748` to gate `vikingos_emotereload` to admins): signature
>   unchanged; body changed `flag = list.Contains(filtered)` -> `flag |= ...` (ildiff 808). **Behaviour-changed, no
>   adaptation**: an adminlist entry in the old `Steam_...`/bare form no longer loses its match when the peer's ID is
>   filtered to the new `V_...` form, so both admin gates become exactly as permissive as vanilla's own admin check -
>   the intended fix, in VikingOS's favour.
> - **`Inventory.AddItem(ItemData)`** (`Trade/TradeRpc.cs:700`, `Trade/TradeTest.cs:633/709`) and `Inventory.RemoveItem`
>   (`Trade/TradeRpc.cs:487`): `AddItem`'s only change is `ldsfld s_bypassCheatChecks` -> `call get_s_bypassCheatChecks`
>   (ildiff 318; 129 -> 129 tokens) inside the `item.m_cheated` branch, which a trade item never enters
>   (`TradeItem.Rebuild` clones the prefab, so `m_cheated` is false - as on 1.0.7). `Inventory.Changed` 68894 gained the
>   `m_cheatedPopup` branch: **behaviour-changed, informational** - if a player trades away the last cheated item in
>   their inventory, vanilla now shows its own `$achievements_dropped_cheated_item` message, exactly as it would on a
>   drop. Nothing for VikingOS to do.
> - **`ItemDrop.DropItem`** (`Trade/TradeRpc.cs:704`, the full-inventory fallback) -> `ItemDrop.Save` ->
>   `SaveToZDO(itemData, zdo, -1)` 70767, whose guard flipped from `index < 0` (1.0.7 line 70716) to `index > -1`: on
>   the index -1 path the quality/variant preservation block is now skipped. On the freshly instantiated ZDO this path
>   always produces, that block was already a no-op (the `GetInt` defaults equal the item's own values), and
>   quality/variant travel in the `s_itemData` package either way (`LoadFromZDO` 70754). Same call vanilla's
>   `Humanoid.DropItem` makes. **Unaffected.**
> - **Reflection**: `AccessTools.Field(Minimap, "m_pins" 56427 / "m_visibleIconTypes" 56321 / "m_sharedMapDataFade" 56327)`
>   (`UI/CompassPins.cs:164-166`); `UiDump.GetSingleton` (`instance`/`m_instance` on `Hud`, `InventoryGui`, `Minimap`,
>   `Chat`); TMP `m_FaceInfo`/`m_Version` (`Chat/ItemIconSprites.cs:244/260`, `Chat/EmoteRenderer.cs:708`);
>   `AccessTools.TypeByName("Marketplace.Modules.KG_Chat.KG_Chat")` (third-party, absent on the testbed:
>   `nothing to override`). None in the delta. **Unaffected.**
> - **Not referenced anywhere in BarrkUI** (grepped over the source root minus bin/obj/compat-against):
>   `Version.*`/`c_networkVersion`/`GetVersionString` (its own `CurrentVersion` consts are the layout-JSON schema and
>   `Plugin.PluginVersion`), `PlayerProfile.s_bypassCheatChecks`, `m_cheated`/`Achievements`/`AnyCheatedItem`,
>   `SaveToZDO`/`LoadFromZDO`/`ZDOVars`/`ZDOExtraData`/`ZDOMan`/`ItemStand`/`Container`,
>   `CookingStation`/`Smelter`/`Fermenter`, `Character.UpdateGroundContact`/`m_onLand`/`Attack`,
>   `TerrainComp`/`Heightmap`, `Player.HaveRequirementItems`/`TryPlacePiece`,
>   `Destructible`/`DropOnDestroyed`/`MineRock`/`Piece.DropResources`/`ItemSets`,
>   `GrapplingPoint`/`RuneStone`/`AchievementUnlockPopup`/`PresentManager`,
>   `ZSteamMatchmaking`/`ZPlayFab*`/`ServerListGui`/`ServerOptionsGUI`/`MasterClient`/`ZoneSystem.TestSpawnLocation`. **n/a.**
> - **The three break classes the 1.0.7 reports missed**: VikingOS implements no game interface (no
>   `Hoverable`/`Interactable`/`IDestructible`/... anywhere), and none of the 37 changed types is an interface; no
>   existing method gained a parameter (the 5 added / 1 removed methods are private `ZDOMan`/`AchievementUnlockPopup`
>   members); no constructor changed signature (`CookingStation`/`PresentManager` `.ctor` body changes are field
>   initialisers; `Terminal.ConsoleCommand`'s ctors are untouched). **Confirmed n/a.**
>
> **Evidence.** refcheck on the staged DLL against the real 1.0.12 Steam `Managed/` folders: client and server both
> `checked 11776 references, 44 Harmony targets (0 dynamic) - RESULT: OK` (exit 0) -
> `scratchpad/refcheck-1012/final-VikingOS-VikingOS-client.txt` and `-server.txt`. Boot on the 1.0.12 Linux dedicated
> server (`Valheim version: l-1.0.12 (network version 40)`), profile `~/valheim-testbed/profiles/final-VikingOS`:
> `BOOTED after 25s`, `Loading [VikingOS 0.9.9]`, `VikingOS v0.9.9 loaded successfully.`, no Harmony/Missing*/TypeLoad
> error; its `BepInEx/LogOutput.log` is byte-identical to the 1.0.7 run of the same profile preserved at
> `profiles/final-VikingOS/logs-1.0.7-run/LogOutput.log` - `scratchpad/boot-1012/final-VikingOS.txt`. Because that
> profile has `Debug Logging = false`, the same DLL was also booted with debug logging on (profile
> `~/valheim-testbed/profiles/v1012-VikingOS`, port 25460, `BOOTED after 25s`): the 22 VikingOS/Harmony lines -
> `health: OK` for Console command, LifecyclePatch, UIFocusPatch, all three `Case preservation ... removed 2
> case-forcing calls as expected`, AlwaysShoutPatch, both RegisterPatch groups, RoutedRpcPatch, SessionPatch, Trading,
> Emotes and Item sharing, plus the expected KG Chat `TypeByName` warning - are identical (profile path normalised) to
> the 1.0.7 debug boot at `profiles/vikingos/BepInEx/LogOutput.log` (2026-09-09, `l-1.0.7 (network version 39)`).
> Copies of both logs: `scratchpad/agents/VikingOS/`. (`scratchpad` =
> `/tmp/claude-1000/-home-rohan-WubarrkCODING/7e501e8a-0a25-46f2-aaca-99a485eceb49/scratchpad`.)
>
> **Still open, unchanged from 2026-09-09**: the seven `UiPatchTypes` remain statically verified only (refcheck, exact
> signature against the 1.0.12 client assembly); a client-side in-game pass has not been done on 1.0.7 or 1.0.12.

> **Applied 2026-09-09 - VikingOS 0.9.9.** Audited from scratch (there was no prior report for this
> project). **No source change was needed**: every one of the 44 Harmony targets and every game member
> VikingOS binds to - including the publicized privates it reaches into on `Hud`, `Chat`, `Minimap`,
> `InventoryGui` and `GuiBar` - is present in 1.0.7 with the shape the code already binds to. The
> only shape change in anything VikingOS touches is `Terminal.ConsoleCommand`'s constructor gaining a
> `hideBehindDevCommands` flag mid-list; the seven `vikingos_*` commands pass their flags by name and
> re-bound at compile time without an edit. What was done: version 0.9.8 -> 0.9.9 in lockstep
> (`BarrkUI.csproj`, `Plugin.cs`, `HexiumDist/manifest.json`), manifest dependency
> `denikson-BepInExPack_Valheim-5.4.2333` -> `5.4.2350` (the 1.0 pack, matching what Wonderland and
> MigrationStation already did), a `HexiumDist/CHANGELOG.md` entry, and this file.
>
> **Evidence.** `dotnet build BarrkUI.csproj -c Release --no-incremental`: 0 errors.
> refcheck (Mono.Cecil, exact signatures) on `bin/Release/net48/VikingOS.dll`:
> client `checked 11776 references, 44 Harmony targets (0 dynamic) - RESULT: OK`;
> server `checked 11776 references, 44 Harmony targets (0 dynamic) - RESULT: OK`.
> Boot-check on the real 1.0.7 Linux dedicated server (BepInEx 5.4.2350, profile
> `~/valheim-testbed/profiles/vikingos`, port 2660, `Debug Logging = true` so the per-patch health
> lines print): `BOOTED after 22s`, `Loading [VikingOS 0.9.9]`, `VikingOS v0.9.9 loaded successfully.`,
> `health: OK` for LifecyclePatch, UIFocusPatch, AlwaysShoutPatch, both RegisterPatch groups,
> RoutedRpcPatch, SessionPatch, Console command, Trading, Emotes and Item sharing, and
> `Case preservation (chat log / titled overload / floating world text) - removed 2 case-forcing
> calls as expected` for all three transpilers. No Harmony/Missing*/TypeLoad errors. The one warning,
> `AccessTools.TypeByName: Could not find type named Marketplace.Modules.KG_Chat.KG_Chat`, is the
> KG Chat soft-dependency probe finding KG Marketplace absent (expected; logged as "nothing to
> override"). Logs: `~/valheim-testbed/profiles/vikingos/BepInEx/LogOutput.log` and
> `.../profiles/vikingos/server-console.log`.
>
> **Left open.** The headless boot applies only `PatchTypes`; the seven `UiPatchTypes` (LayoutBars,
> EmoteRenderer.ChatHookPatch, ChatWindowFix, DropOutsidePatch, WhisperRpc.RegisterPatch,
> ChatCommands.InputTextPatch, PanelTheme) are gated on `RunMode.HasUI` and were verified statically
> only - refcheck resolved all of them against the 1.0.7 client assembly by exact signature, which is
> the same test Harmony applies at `PatchAll`. A client-side in-game pass of the layout editor, the
> chat window and the inventory frame on 1.0.7 has not been done and should be the next session's
> first act. Nothing in this audit suggests it will find anything.

Audited 2026-09-09 against `libs-Tools/1.0/DECOMPILED/assembly_valheim.decompiled.cs` (client 1.0.7,
build 25185596) and `assembly_valheim_SERVER.decompiled.cs` (server 1.0.7, build 25185644), plus
`assembly_guiutils.decompiled.cs` for `GuiBar`. Line numbers below are from those files. Pre-1.0
shapes are from `libs-Tools/OLD/OLD-DECOMPILED ASSEMBLY VALHEIM-build21981559/` where they differ.

---

## 1. Harmony targets

Applied on every process (`Plugin.PatchTypes`):

| Patch class (file) | Target | 1.0.7 shape (decompile line) | Verdict |
|---|---|---|---|
| `SessionState.LifecyclePatch` | `Player.SetLocalPlayer` | `public void SetLocalPlayer()` (10098) | unchanged |
| | `Game.Logout` | `public void Logout(bool save = true, bool changeToStartScene = true)` (100490), one overload | unchanged, by-name binds |
| | `ZNet.Shutdown` | `public void Shutdown(bool save = true)` (79543), one overload | unchanged |
| `SharedUI.UIFocus.UIFocusPatch` (libs-Tools) | `Chat.HasFocus`, `GameCamera.UpdateMouseCapture` x2 | present | unchanged |
| `ChatMessagePatch` (Chat/ChatMessagePatch.cs) | `Terminal.AddString(PlatformUserID, string, Talker.Type, bool)` pinned | 45894, same 4 params | unchanged; body still has exactly one `ToUpper()` (45901) and one `ToLowerInvariant()` (45905) - boot log confirms "removed 2" |
| | `Terminal.AddString(string, string, Talker.Type, bool)` pinned | 45956 | unchanged; `ToUpper` 45963 / `ToLowerInvariant` 45967 |
| | `Chat.AddInworldText(GameObject, long, Vector3, Talker.Type, UserInfo, string)` pinned (x3: transpiler, prefix, postfix) | 41853 private, same 6 params | unchanged; `ToUpper` 41875 / `ToLowerInvariant` 41879 |
| | `Chat.OnNewChatMessage` by-name | `public void OnNewChatMessage(GameObject go, long senderID, Vector3 pos, Talker.Type type, UserInfo sender, string text)` (41755), one overload; patch injects `senderID`, `text` | unchanged, names match |
| `AlwaysShoutPatch` | `Chat.SendText` | `public void SendText(Talker.Type type, string text)` (41955); patch injects `type` | unchanged |
| `ItemShareRpc.RegisterPatch` | `Chat.Awake` | `public override void Awake()` (41602) | unchanged |
| `TradeRpc.RegisterPatch` | `ZNet.Awake` | `private void Awake()` (79227) | unchanged |
| `ChatRelay.RoutedRpcPatch` | `ZRoutedRpc.HandleRoutedRPC` | `private void HandleRoutedRPC(RoutedRPCData data)` (83804); patch param `data` | unchanged, name matches |
| | `ZRoutedRpc.RouteRPC` | `private void RouteRPC(RoutedRPCData rpcData)` (83755); patch param `rpcData` | unchanged, name matches |
| `EmoteLibrary.SessionPatch` | `ZNet.Awake`, `ZNet.Shutdown` | as above | unchanged |
| | `Terminal.InitTerminal` | `private static void InitTerminal()` (43281) | unchanged |
| ServerSync (libs-Tools/ServerSync.cs) | `ZRpc.HandlePackage`, `ZNet.Awake/OnNewConnection/Shutdown/RPC_PeerInfo/Disconnect`, `FejdStartup.ShowConnectError`, `ConfigEntryBase.Get/SetSerializedValue` | present | unchanged (refcheck OK; boot log: `Registered 'wubarrk.VikingOS ConfigSync' RPC`) |

Applied only when `RunMode.HasUI` (`Plugin.UiPatchTypes`; verified statically by refcheck against the
client assembly, not exercised by the headless boot):

| Patch class | Target | 1.0.7 shape | Verdict |
|---|---|---|---|
| `Layout.LayoutBars` | `Hud.SetHealthBarSize` / `SetStaminaBarSize` / `SetAdrenalineBarSize` / `SetEitrBarSize` | all `private void X(float size)` (48258 / 48267 / 48274 / 48281); patch injects `ref float size` | unchanged, names match |
| `EmoteRenderer.ChatHookPatch`, `ChatWindowFix`, `WhisperRpc.RegisterPatch` | `Chat.Awake` | 41602 | unchanged |
| `ChatOverhaulWindow.DropOutsidePatch` | `InventoryGui.OnDropOutside` | `private void OnDropOutside()` (50613) | unchanged |
| `ChatCommands.InputTextPatch` | `Chat.InputText` | `protected override void InputText()` (41927) | unchanged |
| `UI.PanelTheme` | `InventoryGui.Awake` | `private void Awake()` (50124) | unchanged |

Late-bound at runtime (never a `PatchAll` risk, but checked so the feature does not silently go dark):

| Site | Member | 1.0.7 | Verdict |
|---|---|---|---|
| `UI/CompassPins.cs` `Resolve()` (`AccessTools.Field`) | `Minimap.m_pins` | `private List<PinData> m_pins` (56384) | present |
| | `Minimap.m_visibleIconTypes` | `private bool[] m_visibleIconTypes` (56278) | present |
| | `Minimap.m_sharedMapDataFade` | `private float m_sharedMapDataFade` (56284) | present, still `float` (the type guard passes) |
| `Compat/KgChatOverride.cs` | `Marketplace.Modules.KG_Chat.KG_Chat.ApplyKGChat` (third-party) | n/a | absent on the testbed -> "nothing to override" (by design) |

## 2. Catalogue members VikingOS binds directly

| Member (site) | Pre-1.0 | 1.0.7 | Verdict |
|---|---|---|---|
| `Terminal.ConsoleCommand(string, string, ConsoleEvent, ...)` (Diagnostics.cs x5, EmoteLibrary.cs x2) | 12 params: `..., bool allowInDevBuild = false, ConsoleOptionsFetcher optionsFetcher = null, ...` (old 35532) | 13 params: `bool hideBehindDevCommands = false` inserted before `optionsFetcher` (43092) | **shape changed; no edit needed** - all seven calls pass 3 positional args and (in EmoteLibrary) named `isCheat/isNetwork/onlyServer`, so the compiler re-bound them. Boot log: `Console command - ... registered` |
| `ZNet.PlayerInfo` (Trade/TradeRpc.cs:401, Chat/WhisperRpc.cs:333) | struct | reads only `m_name` and `m_characterID` (79007-79009); both survive. `m_serverAssignedDisplayName` was never read here (in 1.0.7 it lives on `m_userInfo`) | unchanged |
| `ZNet.GetPlayerList()`, `ZNet.LocalPlayerCharacterID` | | present | unchanged |
| `ItemDrop.ItemData.GetTooltip()` (Chat/ItemShareRpc.cs:345) | `GetTooltip(int stackOverride = -1)` (old 58396) | same instance overload (69733), still forwards `m_worldLevel`; only the static 6-arg overload gained `bool appending` (69788) | unchanged |
| `ItemData.Clone()`, `GetIcon()`, `m_quality`, `m_variant`, `m_durability`, `m_crafterName`, `m_dropPrefab`, `m_worldLevel`, `m_shared.m_icons/m_name` | | 69398, 69738, 69361, 69363, 69359, 69375, 69390, 69365 | unchanged |
| `Game.m_worldLevel` | | `public static int m_worldLevel` (100354) | unchanged |
| `Minimap.InTextInput()`, `Minimap.SetMapMode(MapMode)`, `Minimap.m_mode` (Layout/LayoutEditor.cs) | | 56567, 57281, 56411 | unchanged |
| `Minimap.PinData.m_type/m_pos/m_ownerID/m_shouldDelete/m_checked/m_icon` (UI/CompassPins.cs) | | present | unchanged |
| `Hud.m_healthBarRoot/m_staminaBar2Root/m_adrenalineBarRoot/m_eitrBarRoot` (Layout/LayoutBars.cs) | | `public RectTransform` (47384, 47443, 47456, 47467) | unchanged |
| `GuiBar.m_width`, `GuiBar.m_originalColor` (UiDump.cs, publicized assembly_guiutils) | | `private float m_width` (guiutils 196), `private Color m_originalColor` (206); `ResetColor` still restores it | unchanged - the "never theme a GuiBar" reasoning still holds |
| `Chat.m_worldTexts`, `Chat.WorldTextInstance` (ChatMessagePatch postfix, publicized) | | `private List<WorldTextInstance> m_worldTexts` (41581) | unchanged |
| `Chat.m_input` (`Terminal.m_input`, GuiInputField from gui_framework) | | present | unchanged |
| `string.GetStableHashCode()` (LayoutMenu, TradeWindow, ChatRelay) | | unchanged (the 2-arg playtest overload was reverted) | unchanged |
| `ZInput.mousePosition` | | not used - VikingOS reads `Event.current.mousePosition` and `Input.mousePosition` (Unity) | n/a |
| Sector API, `VisEquipment`, `ItemStand`, `Inventory.Load`, save paths, `Version.*`, `PlacePiece`, `SetCreator`, `ZDOExtraData`, `Minimap.OnMapRightClick` / `m_explored` | | not referenced anywhere in BarrkUI | n/a |

Every other compile-time binding (11,776 references) is covered by the build against the 1.0.7
assemblies plus refcheck's exact-signature resolution against the real Steam `Managed/` folders.

## 3. What changed in the repo

- `BarrkUI.csproj` `<Version>` 0.9.8 -> 0.9.9; `Plugin.cs` `PluginVersion` 0.9.9;
  `HexiumDist/manifest.json` `version_number` 0.9.9 and dependency `denikson-BepInExPack_Valheim-5.4.2350`.
- `HexiumDist/CHANGELOG.md`: new `[0.9.9]` entry.
- `HexiumDist/plugins/VikingOS.dll`: rebuilt (md5 `4e967221ed80b99c9870de336a850ddb`, identical to
  `bin/Release/net48/VikingOS.dll`) by the csproj's PostBuild MakeDir/Copy target.
- No `.cs` file other than `Plugin.cs` (version constant) was edited. Git was not touched: 0.9.7 and
  0.9.8 remain uncommitted in the working tree exactly as HANDOFF.md describes, with these edits on top.
