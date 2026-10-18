#!/bin/bash
# deploy_admin.sh <new VikingOS.dll> [--dry-run DIR]
#   Puts a VikingOS build into the VALtima Online - ADMIN profile, the way the standing rules say:
#   Valheim closed, the expected DLL found there (md5 check), the old DLL kept as VikingOS.dll.bak-<md5 prefix> (NEVER overwriting an
#   existing .bak), and the file REPLACED (temp name beside it, then mv over) - never written into, because Gale hard-links the plugin
#   files to its cache and a write through the link would change the cached copy too.
#   --dry-run DIR uses DIR as the plugin folder (for testing this script) and skips the Valheim check.
set -u
NEW="${1:?usage: deploy_admin.sh <new VikingOS.dll> [--dry-run DIR]}"
DIR="/home/rohan/.local/share/com.kesomannen.gale/valheim/profiles/VALtima Online - ADMIN/BepInEx/plugins/Wubarrk-VikingOS"
EXPECT_PREFIX="1bde26d8"          # the 0.10.0-beta.1 DLL Gale installed at 18:07 on 2026-10-11
DRY=0
if [ "${2:-}" = "--dry-run" ]; then DIR="${3:?dry-run needs a directory}"; DRY=1; fi
fail() { echo "ABORT: $*"; exit 1; }

[ -f "$NEW" ] || fail "no such file: $NEW"
[ -d "$DIR" ] || fail "no plugin folder: $DIR"
CUR="$DIR/VikingOS.dll"
[ -f "$CUR" ] || fail "no VikingOS.dll in $DIR"

if [ "$DRY" = 0 ]; then
  if pgrep -f "valheim.x86_64|Valheim.exe" >/dev/null 2>&1 && ! pgrep -f "valheim_server" >/dev/null 2>&1; then fail "Valheim looks to be running - close it first"; fi
  if pgrep -x "valheim.x86_64" >/dev/null 2>&1; then fail "Valheim (valheim.x86_64) is running - close it first"; fi
fi

CURMD5=$(md5sum "$CUR" | cut -d' ' -f1)
NEWMD5=$(md5sum "$NEW" | cut -d' ' -f1)
echo "installed now : $CURMD5 ($(stat -c %s "$CUR") bytes, link count $(stat -c %h "$CUR"))"
echo "to install    : $NEWMD5 ($(stat -c %s "$NEW") bytes)"
[ "$CURMD5" = "$NEWMD5" ] && fail "the same build is already installed"
case "$CURMD5" in "$EXPECT_PREFIX"*) ;; *) fail "the installed DLL is not the expected $EXPECT_PREFIX... build; look before replacing it (someone changed ADMIN)";; esac

BAK="$CUR.bak-${CURMD5:0:8}"
if [ -e "$BAK" ]; then fail "$BAK already exists; will not overwrite a backup"; fi

cp -p "$CUR" "$BAK" || fail "could not make the backup"
[ "$(md5sum "$BAK" | cut -d' ' -f1)" = "$CURMD5" ] || fail "the backup does not match"

TMP="$DIR/.VikingOS.dll.new-$$"
cp "$NEW" "$TMP" || fail "could not copy the new DLL beside the old one"
[ "$(md5sum "$TMP" | cut -d' ' -f1)" = "$NEWMD5" ] || { rm -f "$TMP"; fail "the copy does not match"; }
mv -f "$TMP" "$CUR" || fail "could not move the new DLL into place"

NOW=$(md5sum "$CUR" | cut -d' ' -f1)
[ "$NOW" = "$NEWMD5" ] || fail "after the move the DLL is $NOW, not $NEWMD5"
echo "DONE: $CUR is now $NOW (link count $(stat -c %h "$CUR")); the previous build is kept as $(basename "$BAK")"
