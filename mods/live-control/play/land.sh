#!/bin/bash
# Walks to the lever, pulls it and waits until the ship has landed.
cd "$(dirname "$0")"
node cli.mjs walk_to '{"x":8.3,"y":0.8,"z":-14.3,"within":0.4,"straight":true}' | tr -d '\n '
node cli.mjs use '{"name":"StartGameLever"}' | tr -d '\n '; echo
for i in $(seq 1 60); do if node cli.mjs game_state | grep -q '"landed"'; then echo landed; break; fi; sleep 1; done
