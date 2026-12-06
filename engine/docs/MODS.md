# Cheats (F8) and mods

## The F8 cheats menu

Press **F8** in the game. While the menu is open, the game gets no keyboard. Press F8 again or Esc to close it.
When the menu has more lines than fit, it scrolls with the cursor.

### The trainer (top of the menu)

These cheats call the game's own functions instead of writing a number found in memory. Their addresses
come from the map of the VIper trainer in the Whiplash contribution
(github.com/Ancient-Souzou/Whiplash-Contribution, LGPL), made for the game's executable, version 1.0.2.1.
At start the runtime compares every function with the bytes that map expects. A function that differs turns
off only the cheats that use it ("NOT IN THIS VERSION").

| Line | What it does |
|---|---|
| INVINCIBLE | No damage of any kind (the player's damage multipliers at 0). It also gets the player up when downed and fills the health again when something skips the multipliers. Switched off, the player's own multipliers come back. |
| INFINITE AMMO | Shots use no ammunition, so no reloading, and the reserve never runs out. |
| INFINITE STAMINA | Sprinting, swimming and climbing never tire the player. |
| NEVER WANTED | Clears the wanted level, sets the highest level to 0 and makes the police ignore crimes. Switched off, the highest level is 6 again. |
| RUN SPEED | 1.0x, 1.25x, 1.5x or 2.0x sprint (Enter or Left/Right). |
| HEAL NOW | Full health, getting the player up first when downed. |
| WANTED LEVEL | Shows the level. Type 0 to 6 and press Enter to set it; Enter with nothing typed clears it. In the player's neighbourhood the game keeps it at 0, and the menu says so. |
| ALLOW WEAPONS | Turns on the game's weapons switch for the player. The neighbourhood's own rule ("You can't equip a weapon while in your neighborhood") still applies. |
| HEALTH+ARMOUR+CAR (GAME'S) | The game's own health cheat: health, armour, the player's vehicle repaired, fire put out. It marks the profile as having used cheats, as the game's cheats do. |
| NEXT WEATHER | The game's weather cheat: the next weather type. |
| SPAWN CAR | Left/Right picks one of the 8 cars of the game's vehicle cheats, Enter asks for it; it appears beside the player a moment later. |
| REPAIR MY CAR | The player's vehicle (the one they are in, or the last one) repaired, as the health cheat does. |

On WANTED LEVEL, Left and Right take one star off or add one, through the game's own wanted cheats.

The game's own cheats were found from its cheat handler: each pad button becomes a letter
(`image+0x3013500`), and a matched code runs one entry of a table at `image+0x63B6D10`. Entry 2 is health,
armour and repair (`image+0x30119E0`); 3 and 4 add or take off a star (`image+0x2367300`, `image+0x2367CB0`);
6 is the next weather (`image+0x23720A0`); 7 to 15 spawn a vehicle (`image+0x3011D30`, 8 models). Entries 0, 1
and 5 only show a message or do nothing.

Enter or Left/Right switches a line on or off. The switches are applied again twice a second and on every
new player ped (a death, another character), so a mission that resets one does not undo it. They are kept
in `trainer.txt` in the mods folder and are on again at the next start; delete the file to start with
everything off. `VICTORY_TRAINER=0` leaves the game's code untouched and turns the trainer off.

How it runs: the game's cheat-input handler (`image+0x1BAE8B0`) runs on the game's own threads several times
a second. Its first 7 bytes are replaced with a jump to a small stub that does the trainer's work and then
runs them.

### Finding a value: money, health, ammunition

1. On **KIND OF VALUE**, Left/Right picks **WHOLE NUMBER** (money, ammunition) or **DECIMAL** (health,
   armour).
2. Type the value the game shows with the digits on the top row (the keypad marks problems), then press
   **Enter**. The menu searches the game's memory and shows how many places hold it.
3. Back in the game, change the value: spend money, take a hit. Open F8, type the new value, Enter. Do it
   again until a few places are left. If you can't read the exact value, use **SEARCH AGAIN: CHANGED /
   UNCHANGED / WENT UP / WENT DOWN**.
4. With 8 places or fewer, each one is listed. **Enter** on a place keeps it.

### Using a kept value

- **Enter**: sets the kept value to the number you typed (money, for example).
- **Left/Right**: freezes it. It is written again every frame, so infinite health or infinite ammunition.
  With a number typed, it freezes at that number.
- **Delete**: forgets the kept value.

Places change each time the game starts. Search again in each game.

### What writes a value (W)

On a kept value, **W** watches up to four kept places with the processor's debug registers: each instruction
of the game that writes one is logged (`cheats watch:` in the session log) with its offset in the game's
image, its registers and the return addresses on its stack. The menu counts the writes. W again stops.

Use it when setting a value changes nothing on screen: the place is a copy, and the instruction that writes
it read the real value just before (the log names the registers it came from).

## The cheats table (`cheats.txt`)

Named cheats live in **cheats.txt** in the mods folder. They come first in the F8 menu, by name. The file is
plain text, not code: it is read even with `VICTORY_MODS=0`.

```
# name | kind | address [| value]   (example lines: the paths are made up)
Money          | whole   | [[image+4A1B2C0]+18]+40
Health         | decimal | [image+52C0A10]+280
Infinite ammo  | whole   | [[image+52C0A10]+10C8]+20 | 9999
```

- **kind**: `whole` (32-bit whole number), `decimal` (32-bit decimal), `byte`.
- **address**: `image+offset` (hexadecimal) is the game's executable in memory; `[...]` reads the 8-byte
  pointer there; `+offset` / `-offset` adds. A path from the image stays the same from one game to the next,
  where a search's place does not.
- **value** (optional): the line is a switch. ON writes the value every frame.

In the menu: **Enter** sets the number typed (or turns a switch on and off), **Left/Right** freezes the
value. A line shows `NOT LOADED` while a pointer on its path is null (before the world loads).

## Mods

A mod is a DLL in the **mods** folder beside victory.exe (`%LOCALAPPDATA%\VIctory\app\mods` for the
launcher's game). `VICTORY_MODS_DIR` names another folder; `VICTORY_MODS=0` loads none. Every DLL there is
loaded before the game starts, and its lines appear at the end of the F8 menu. `cheats.txt` in the same
folder is the cheats table (above).

**A mod is someone else's code running inside the game, with your account's rights.** Only put in DLLs
whose source you trust.

### Writing one

Export this from a DLL (C ABI):

```c
int victory_mod_init(const VictoryModApi *api);   /* 0: loaded */

typedef struct {
    uint32_t version;                 /* 1; grows when fields are added at the end */
    uintptr_t image_base, image_size; /* the game's executable in memory */
    bool (*read)(uintptr_t at, uint8_t *out, size_t len);        /* false: not readable */
    bool (*write)(uintptr_t at, const uint8_t *data, size_t len);
    void (*log)(const char *line);                              /* into the session log */
    void (*add_switch)(const char *name, void (*f)(bool on, void *user), void *user);
    void (*add_action)(const char *name, void (*f)(void *user), void *user);
    void (*on_frame)(void (*f)(void *user), void *user);        /* every frame */
} VictoryModApi;
```

Strings are UTF-8 and copied. The F8 menu shows names in capitals, up to 28 characters. Calls to `f`
come on the thread that presents frames: keep them short.

`mods/hello-mod` is a complete example in Rust. Build it with `cargo build --release`, then copy
`target/release/hello_mod.dll` into the mods folder.
