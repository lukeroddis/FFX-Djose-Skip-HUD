// SPDX-License-Identifier: MIT

namespace SkipHud;

/// <summary>Reads what every skip needs from the game.</summary>
internal static unsafe class GameReader {
    /// <summary>The characters switched on in this map; empty if the list is not there.</summary>
    public static List<nint> Actors() {
        List<nint> on = [];
        Actor* all = Globals.actors; int count = FhUtil.get_at<int>(GameMemory.ACTORS_COUNT);
        if (all == null || count is <= 0 or > 512) return on;
        for (int i = 0; i < count; i++) if ((all[i].chr_enabled & 0xFF) != 0) on.Add((nint)(all + i));
        return on;
    }
    /// <summary>A character with this id is on the map.</summary>
    public static bool IsHere(ushort id) {
        foreach (nint a in Actors()) if (((Actor*)a)->chr_id == id) return true;
        return false;
    }
    /// <summary>(x, z) on the ground.</summary>
    public static Vector2 GroundPos(Actor* a) => new(a->chr_pos_vec.X, a->chr_pos_vec.Z);

    /// <summary>The game's menu flags that are on, one bit each (see PauseNote).  0: none.</summary>
    public static int Menus() {
        int on = 0;
        for (int i = 0; i < GameMemory.MENUS.Length; i++) if (FhUtil.get_at<int>(GameMemory.MENUS[i]) != 0) on |= 1 << i;
        return on;
    }

    /// <summary>The field camera; null if there is none at the moment.</summary>
    public static Camera? FieldCamera(Vector2 display) {
        float[] m = new float[Camera.VALUES];
        for (int i = 0; i < m.Length; i++) m[i] = FhUtil.get_at<float>(GameMemory.CAMERA + 4 * i);
        return Camera.From(m, display);
    }
}
