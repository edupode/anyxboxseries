# Cheats roadmap

What players asked for (edupode, 2 Dec 2026), in the order it is being done. Each item is tried in a game, with
pictures, before it is called working.

## Done or in testing

| Cheat | State |
|---|---|
| Invisible | Works (the player is gone, the shadow stays; seen in a game, 2 Dec) |
| Super jump | Works (seen; force lowered after the first try threw the player too high) |
| Bodyguards (3 people near) | Runs; people walked up to the player in the pictures; to be checked longer |
| Never fall over, breathe under water | Run without error; not yet seen |
| Bulletproof tyres, car repairs itself, faster car | Run without error; not yet seen |
| Built-in places: home mailbox, home safe, product stash | Done (top of GO TO PLACE) |
| Money (PLAYER: any amount typed, - takes; +$1,000,000) | Works and is kept in saves: the cash is in the character's pocket at once (seen 2 Dec: 10,000 made, then the mailbox's 140, HUD $10,140); the trainer lifts the game's cash limits at start, so a save keeps any amount (seen 2 Dec: $320,000 in the pocket and $982,480 at home loaded back). Load such a save with the trainer on: without it the game cuts the pocket to $20,000. The HUD's figure follows at the game's next change of money (a pickup, a buy) or at the next load |
| Explosion ahead, blow up the cars around, pop the heads | Work (seen 2 Dec): the "no explosion" was kind 0, which makes nothing in this game; kind 1 (now the default) is a fireball, 2 to 4 smoke and fire (`trainer explosiontype <n>`); 12 cars blew up and burned. Close by, they kill the player too |
| Drunk | Works (seen 2 Dec: the player staggers) |
| Put out the fires around, call off the police reports, dry off, make this car yours, unlock the cars around (9 unlocked) | Run without error (2 Dec); the fires around were put out after the cars burned |
| Unbreakable car (no dents), car always clean, heal fast, no gravity, everyone ignores you, people run from you | Run without error; not yet seen clearly in pictures |
| Save editor (launcher) | Works on a save: each character's pocket and home stash set to any amount, JSON out and back in, a backup before each change; the game loads the written save (see below) |

## Next

1. Explosive punches (the player not hurt) and explosive bullets, now that explosions work.
2. Any item of the game (cocaine and the rest): the money cheat's record (image+0xCEE0B0) with another
   definition hash makes any item (`trainer createitem <hash> <amount> <container>`); still to find: each item's
   hash and the container it belongs in, and a way to have the HUD refresh at once.
3. Endless amounts in bags (money and product), several bags.
4. Endless focus; slow motion on a key.
5. Save editor, the rest of it (in testing, 5 Dec 2026): new tabs for weapons (ammo filled and the missing types,
   every checked gun, finishes, extra parts, owned variants made usable), wardrobe (every piece the game itself has
   written in a save; the saved outfits, experimental), cars (every garage, turbo/transmission/nitrous on parked
   cars), progress (challenges, profile awards, stunts, meditation, checked activities, the 62 cheats, collectibles,
   map places, robberies, hoops, gyms, compendium) and each character's capacity bars, all from Save Garage by
   NotHGM. On two saves every option applied without an error and the written save read back the same, and the
   edited save loaded in the game (VIctory 0.3.60 build, 5 Dec 2026): longer health and stamina bars, and the
   game itself announcing a garage's vehicle as unlocked. Still to look at in the game: the weapon wheel and the
   wardrobe. Position stays for later (Export JSON, change it by hand, Import JSON).
   1.5.0 (6 Dec 2026): **Everything**, every value of a save in a searchable tree (set, copy or remove a list
   item, undo), with the game's hashed names shown where known (513 names; 556 values named in a test save);
   **Compare with another save**; and **New save from this one** (a free SARC0001-0014 slot, the tabs at their most
   if asked). Checked on two saves by `tests
un.cmd` (every path found back, export/import identical, the new
   slot decodes to the save with its title, folder, header and manifest as the engine writes them); the new slot
   is not yet loaded from the game's menu.
   1.6.0 (6 Dec 2026): **What this is** in Everything: every value explained (what it is, its kind, its part of the
   save and tab; about 100 keys and 20 parts known), and **six languages** (EN, PT, FR, ES, DE, IT; 436 texts each,
   from `tests/lang.py`). Story missions are next: what changes between saves before and after
   a mission, found with Compare.
6. Lucia unlocked; locks opened in one press; trackers off cars as if they were the player's; unlock all.
7. Easter eggs as built-in places (coordinates checked in a game each).
8. Start any mission (START_NEW_SCRIPT_WITH_NAME_HASH exists; a mission out of order may break progress: on a
   save copy only, the game's own replay if there is one).
9. Every NPC as one chosen character (needs a way to change a person's model; none found by name yet).
10. Developer things left in the game (asked 2 Dec 2026): the master build has no developer menu in its code (its
    27,686 readable strings have no menu, widget or console names; the menus are compiled out). Its scripts were
    asked by name (`trainer scriptexists <names...>`, 2 Dec): of 78 usual debug-menu names (debug, debug_menu,
    dev_menu, test_menu, cheat_menu, mission_launcher, z_menu, j_skip, bugstar, qa_menu...) none is there; only
    `gym` is (what it does is not known yet). The game keeps its own cheat table (16 entries, `trainer gamecheat <n>`; 0 and
    1 are one function not named yet, 5 is empty; the 62 cheats of the final game, one by one: [GAME-CHEATS.md](GAME-CHEATS.md)). Next: the names in the game's script archives instead of guesses.

## Asked, and why not now

- Multiplayer: the game runs one world; a local server is easy, keeping two worlds in step inside the game is not.
  A first study could be "a friend's character seen walking in your world".
- The world in the cloud and only the picture at home: that is cloud gaming (the whole game on a cloud PC,
  streamed with Sunshine and Moonlight); possible per player, at a cost, and only for one's own copy.
