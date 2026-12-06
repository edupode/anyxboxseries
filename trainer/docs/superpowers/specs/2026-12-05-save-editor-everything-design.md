# Save editor: edit everything, and a save creator

Date: 5 Dec 2026. Repository: Xbox Game Trainer (launcher/, C#, .NET Framework 4, built by `build.cmd`).

## Why

edupode wants to be able to change **anything** in a story save, not only what the existing tabs know (money,
characters, weapons, wardrobe, cars, progress, world). The story missions (50 % of the 100 % figure) are read only
today, and nobody knows yet everything the game changes when a mission ends. They also want to make a new save with
everything applied without touching the one they play on.

Agreed order (5 Dec 2026): (1) an "everything" tab and the save creator, this document; (2) a search for a hidden
developer menu in the game's script archives; (3) story missions as a proper option, learnt by comparing saves made
before and after missions. Parts 2 and 3 get their own documents.

## Goals

1. **Everything tab** ("Tudo" / "Everything"): every value of the save's JSON in a tree, editable.
   - Keys shown by name where the editor knows the string behind the hash (`$0x92f37a48` → `totalprogressmade`), else
     the hash.
   - Search by name, hash or value; jump between hits.
   - Edit any leaf (number, string, true/false), keeping its kind: a number stays a number of the same form (an integer
     stays an integer), refused with a message otherwise.
   - Copy an array item to the end of the same array, and remove an array item (how a missing weapon or car record
     would be added by hand).
   - Changes are queued like the other tabs' and written by the same **Write** step: backup first, then the save.
2. **Compare**: pick a second save (another slot, a backup or a file) and list every value that differs, as tree
   paths with the two values; a click opens the path in the tree. This is the tool part 3 needs.
3. **Save creator** ("Novo save a partir deste" / "New save from this one"):
   - Source: the slot open in the editor. Target: a free slot number the player picks; a name for the save (the title
     the game's load menu shows).
   - Options: just a copy, or "everything at most": money at $50,000,000 for both characters (pocket and stash), the
     Lucia/Jason bars and skills at most, all weapons with full ammo, every garage and car upgrade, every progress and
     world option the editor offers (the safe ones: not the options marked unverified), the 62 cheats.
   - Writes a new container next to the source, in the layout the engine uses (below); the source is never written.

## Non-goals

- Story missions marked done (part 3).
- A save made from nothing: a save has thousands of values only the game writes, and shipping a game-made save as a
  template would put game content in the repository.
- Editing the parts of the file outside the JSON (header fields other than title, slot name and number, which the
  creator sets).

## Anti-goals (a failure even if it works)

- A save written without its backup, or a source slot changed by the creator.
- Any game file, game-made save or anything extracted from the game in the repository or the release.
- A slow or frozen window on a 360 KB save (the tree must open in well under a second).
- An existing tab that stops working, or Export/Import JSON that changes meaning.

## Constraints and what is known

- The decoded save (JSAV) is an index of 20-byte entries, then one JSON document `{"CodeSaveBlocks":[...],
  "ScriptSaveBlocks":[...]}`. `SaveMoney.ExportJson` / `ImportJson` already turn it into text and back, refusing a
  JSON whose blocks moved, and remake the index; the everything tab edits that text and goes through `ImportJson`.
- `JNode` (SaveMoney.cs) parses with start/end offsets: an edit replaces a token in the text, as the other modules do.
- Known names: the string tables already in Save*Data.cs and the names in the modules, hashed with
  `SaveCodec.Joaat`, make the name map. Nothing of the game is added for it.
- Container on disk (crates/victory-hle/src/modules/xgamesave.rs, VIctory engine): folder
  `<readable name>~<FNV-1a 64 of the exact name, 16 hex>`, then `v<n>` holding the blobs `0` (the save) and `1` (its
  Save Game Header, `SaveCodec.SaveGameHeader`) and `manifest` (u32 length + bytes for the name, the display name,
  then each blob name). In the saves seen the display name is the container name (`SARC0000`) and the blobs are
  named `Save Game Data` and `Save Game Header`. Slots seen: `SARC0000` (manual) and `SARC0015` (the autosave). The save header holds the
  title (0x028, UTF-16), slot name (0x128), slot number (0x15C) and a checksum (0x160) that `SaveCodec.Encode` makes.
- Other builds (NV, Foxhound...) may keep saves in another layout; the creator works where the editor found the
  source slot in this layout and says so otherwise.
- UI: the editor's own controls (PsForm, PsTabs, PsList...); English and Portuguese strings through `App.L`.
- Credits: the tree and compare are our own; the creator's "everything" runs the existing modules (Save Garage based,
  already credited).

## Approaches considered

1. **Everything tab now, story later (picked by edupode, 5 Dec).** Everything editable at once, most values without a
   known meaning, backups as the safety net; the compare view then serves the story research.
2. Story missions first as a proper option: slow, needs saves before and after missions that do not exist yet, risk
   of a stuck story; left for part 3.
3. Only the Export/Import JSON already there: everything is editable by hand today, but no search by name, no
   compare and easy to break the JSON; not enough for "everything".

## Calls made after the builder check (the designer's, for edupode to check)

- **Copying an array item:** the copy is literal, appended at the end of the list. (Found while building: the
  inventories are stored column by column, one typed list per field, so there is no item record with its own GUID
  to re-issue; a whole item is one entry in each column.) The window says the game may not accept two equal
  entries.
- **The new slot's identity:** the creator sets everything that names the slot together: container folder and
  manifest (name and display name `SARCnnnn`), header slot name (0x128) and number (0x15C), autosave mark (0x150) off,
  title (0x028), and the Save Game Header made from the result. Which numbers the load menu lists is checked in a
  game before the creator offers them; until then it offers only the numbers seen working.
- **A tab option and a tree edit on the same value in one Write:** the tabs' options are applied first, the tree's
  edits last, so the tree wins; the log names every value both touched. After Write the tree is read again.
- **Parsing for the tree:** a parser of its own that keeps key order and duplicate keys (`JNode` keeps neither), so
  no value is hidden; `JNode` stays as it is for the modules.

## Left to the builder

- The tree control (WinForms TreeView, owner-drawn in the editor's style, filled lazily as nodes open) and the layout
  of the tab.
- How the slot number is offered (the free numbers between the manual slots and the autosave), and what happens if a
  slot number the game does not list is picked: check in a game which numbers its load menu shows.
- The order in which the creator runs the modules, and its log.
- Tests: the editor has no test project; a small console harness (as used before for the save modules) that opens
  the two test saves, edits through the tree path, compares, creates a slot and reads every result back.
- In the game (VIctory isolated run copy, `victory-vram-run`): the created slot shows in the load menu with its title
  and loads; a value changed in the tree shows in the game. Captures taken and looked at.
