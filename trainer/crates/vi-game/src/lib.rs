//! Julia's Trainer Mod Loader (formerly Xbox Game Trainer), by edupode: https://github.com/edupode/Xbox-game-trainer
//!
//! The game plumbing the trainer (`victory-cheats`) and every mod share: reading and writing the game's memory,
//! sites (a place in the game's exe and the bytes expected there), hooks, natives, finding the game's image, and
//! one hook on the game's own thread that the trainer and the mods all register on (`thread`).

pub mod hook;
pub mod image;
pub mod mem;
pub mod native;
pub mod site;
pub mod thread;
pub mod world;
