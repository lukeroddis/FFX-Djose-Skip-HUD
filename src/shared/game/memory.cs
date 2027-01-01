// SPDX-License-Identifier: MIT

namespace SkipHud;

/// <summary>Where the game keeps what the HUD reads: offsets from the start of FFX.exe.  The HUD never writes to any of them.</summary>
internal static class GameMemory {
    public const nint ACTORS_COUNT  = 0x1FC44E0; // int: how many characters the map has
    public const nint FRAME_COUNTER = 0x88FBAC;  // uint, +1 per game logic frame
    public const nint BATTLE_STATE  = 0xD2A8E0;  // byte, 0 on the field
    public const nint AREA          = 0xD2CA90;  // ushort, the number of the area the game is in, 23 at the title screen
    public const nint ENCOUNTERS_ON = 0x8421D8;  // byte, 1 on, 0 off (PC Booster)
    public const nint GAME_SPEED    = 0x8E82B4;  // byte, 0 normal, 1 = x2, 2 = x4 (PC Booster)
    public const nint STEPS_LEFT    = 0xEFB808;  // int, steps the main loop still has to run in this frame
    // ints, not 0 while the field stands still: the triangle menu, the pause, and one more the main loop checks with them.
    // The Escape menu sets none: the main loop stops, and the frame counter has jumped when it goes on
    public static readonly nint[] MENUS = [0xF40824, 0xF40828, 0xF4082C];
    // ushort, the pad's buttons held this frame, one bit each (port 0).  0x10-0x80 are the four face buttons
    public const nint   PAD_HELD    = 0xF30288 + 0x98;
    public const ushort FACE_BUTTON = 0x10;
    public const int    FACE_BUTTONS = 4;
    // floats: the field camera's world-to-camera matrix, then the PS2's projection values (see Camera)
    public const nint CAMERA        = 0xD3FCD0;

    // ---- the game's scripts ("Atel"): bytes from the start of the controller and of a worker ----
    public const int CTRL_TALK_BUTTON  = 0x1E4;  // byte: the talk button as the game reads it, 0 while a text box is up
    public const int WORKER_PRIORITY   = 0x32;   // byte: the priority the worker's script runs at
    public const int WORKER_ACTOR      = 0x9C;   // pointer to the worker's character
}
