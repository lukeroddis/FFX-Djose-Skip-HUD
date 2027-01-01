// SPDX-License-Identifier: MIT

namespace DjoseHud;

/* Reading where everyone on the Djose Highroad is. */
public sealed unsafe partial class DjoseHudModule {
    private const int CRUSADER_WORKER = 10;   // the purple Crusader is script worker w0A
    private const int PRIEST_WORKER   = 12;   // and the Priest w0C

    /// <summary>What the game loop reads each step.</summary>
    /// <param name="Priority">the priority the Crusader's script runs at: 7 while he talks and prays</param>
    /// <param name="Button">the talk button, 0 while a text box is up</param>
    /// <param name="PriestTalks">the Priest's talk script runs: his text is open, and Tidus cannot walk</param>
    private readonly record struct Scene(Positions At, int Priority, int Button, bool PriestTalks);

    /// <summary>Null when Tidus or the purple Crusader is not here (another map, a load).</summary>
    private static Scene? read_scene() {
        int priority = 0, button = 0;
        bool priest = false;
        Actor* purple = null;   // the purple Crusader, if his script says which character he is
        Fahrenheit.Atel.AtelWorkerController* ctrl = Globals.Atel.current_controller;
        if (ctrl != null) {
            button = ((byte*)ctrl)[GameMemory.CTRL_TALK_BUTTON];
            if (CRUSADER_WORKER < ctrl->count_0xb58) {
                byte* w  = (byte*)ctrl->worker(CRUSADER_WORKER);
                priority = w[GameMemory.WORKER_PRIORITY];
                purple   = *(Actor**)(w + GameMemory.WORKER_ACTOR);
            }
            if (PRIEST_WORKER < ctrl->count_0xb58) priest = ((byte*)ctrl->worker(PRIEST_WORKER))[GameMemory.WORKER_PRIORITY] == TALK_PRIORITY;
        }

        Vector2? tidus = null, chocobo = null, clasko = null, elma = null;   // the first of each
        Actor* crusader = null; double crusader_off = double.MaxValue;
        foreach (nint ptr in GameReader.Actors()) {
            Actor* a = (Actor*)ptr;
            switch (a->chr_id) {
                case Characters.TIDUS:   tidus   ??= GameReader.GroundPos(a); break;
                case Characters.CHOCOBO: chocobo ??= GameReader.GroundPos(a); break;
                case Characters.CLASKO:  clasko  ??= GameReader.GroundPos(a); break;
                case Characters.ELMA:    elma    ??= GameReader.GroundPos(a); break;
                case Characters.CRUSADER:   // if the script does not say which: the one closest to his road
                    double off = a == purple ? -1 : Math.Abs(Highroad.OnRoad(GameReader.GroundPos(a)).across);
                    if (off < crusader_off) { crusader = a; crusader_off = off; }
                    break;
            }
        }
        if (tidus is not Vector2 t || crusader == null) return null;
        return new(new(t, GameReader.GroundPos(crusader), crusader->chr_rotation_rad, chocobo, clasko, elma), priority, button, priest);
    }
}
