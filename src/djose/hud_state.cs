// SPDX-License-Identifier: MIT

namespace DjoseHud;

/// <summary>Everything the HUD draws from, as it was at one moment.  The game loop makes it and the drawing only reads it.</summary>
/// <param name="Widgets">false: only the title, because the game is in another area (see AreaRule)</param>
/// <param name="Log">the last lines, oldest first</param>
/// <param name="Trail">everyone's places, one per game step, the newest last; empty when the Crusader is not here</param>
/// <param name="Results">how many attempts ended each way this session, in the order of Outcome</param>
/// <param name="Covered">a battle or a menu of the game is on screen (see CoverRule)</param>
/// <param name="Area">for the debug line: the game's number of the area</param>
/// <param name="OnMap">Tidus and the Crusader are both on the Djose Highroad</param>
/// <param name="ExtraSteps">for the debug line: steps the game's frame counter did not count</param>
/// <param name="CounterJumps">for the debug line: times it went up by more than one</param>
internal sealed record HudState(bool Widgets, bool Covered, int Area, LogLine[] Log, BarsState? Bars, Positions[] Trail, int[] Results, Closeup[] Closeups, TurboStats Turbo, EncounterState Encounters,
                                uint Frame, int Attempt, bool OnMap, long ExtraSteps, long CounterJumps);
