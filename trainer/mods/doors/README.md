# Doors (mod for Julia's Trainer Mod Loader)

*By edupode. Needs a game test by edupode: nothing here has run in the game yet.*

Push a locked door to open it. If the game keeps locking it again, hold **Alt + O** while pushing.
This retries every frame and clears movement blocks across the loaded door pool. Use it outside missions.
Releasing the keys stops the extra scans. It does not relock doors or create interiors behind static props.

## Design

The game keeps a record for every map entity a script touches (doors among them) in one pool (the global at
rva `0x07C22DF0`, laid out like the ped and vehicle pools). A door's record holds its open ratio as a half float at
`+0xEA` (what `IS_DOOR_CLOSED` reads) and its flags at `+0x34`. Before a door moves, the game asks `DOOR_CAN_MOVE`
(rva `0x02C17F30`) about those flags:

- bit `0x1` locked: the door may close, not open;
- bits `0x80000`, `0x100000`, `0x200000`: the door may not move at all.

Four times a second the mod walks the live records and takes the lock bit off each one whose open ratio is a real
ratio (between -1 and 1; other records are left alone). With `force = on` it also takes the three blocks off.

Found by reading the 1.0.2.1 exe: `IS_DOOR_CLOSED`'s handler and the open-ratio setter (`0x63A4C87D28A78ABD`,
`DOOR_SET_RATIO` at rva `0x02C17FC0`) both read those fields; the pool's free function (rva `0x015A7460`) reads the
global. The mod checks those three functions' bytes before it touches anything, and stops if the records are
smaller than the fields it knows.

## doors.ini (beside doors.dll, optional)

```ini
force = off      ; on: also open doors a mission holds shut (may break a mission's scene)
every_ms = 250   ; how often the locks are taken off (50 to 5000)
```

## What still needs checking in the game

Whether a script locks its door again every frame (the mod takes it off again four times a second), whether doors
outside the door records (plain props) exist that should open, and whether `force` breaks missions.
