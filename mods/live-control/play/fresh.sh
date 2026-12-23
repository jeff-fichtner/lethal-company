#!/bin/bash
# Closes the bot's game if it runs, publishes the mod, and starts a new session on a save file: fresh.sh <file> [-Show]
set -e
cd "$(dirname "$0")/.."
game=$(sed -n 's/^LC_BOT_GAME=//p' ../../.env | tr -d '\r')
if [ -f "$game/pid.txt" ]; then taskkill //PID "$(tr -d '\r\n' < "$game/pid.txt")" //F > /dev/null 2>&1 || true; sleep 2; fi
pwsh -NoProfile publish.ps1 | tail -2
pwsh -NoProfile start-bot-game.ps1 $2
sleep 8
node play/cli.mjs start_session "{\"file\":${1:?which save file}}" | tr -d '\n '
echo
