// SPDX-License-Identifier: MIT

namespace SkipHud;

/// <summary>What a line of the log is about.  It decides the line's colour (Col.Of).</summary>
internal enum LogKind { Info, Talk, Trigger, Good, Bad, Warn }

/// <summary>One line of the log.</summary>
/// <param name="Frame">when it happened: a game step from the Detector, the game's own frame counter once it is in the log</param>
internal readonly record struct LogLine(long Frame, string Text, LogKind Kind);
