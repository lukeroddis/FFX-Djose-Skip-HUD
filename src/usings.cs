global using System;
global using System.Collections.Generic;
global using System.Globalization;
global using System.IO;
global using System.Linq;
global using System.Numerics;
global using System.Text;
global using System.Threading;
global using Fahrenheit;
global using Fahrenheit.Events;
global using Fahrenheit.FFX;
global using Hexa.NET.ImGui;

// the mod draws with Direct3D 11, so it is a Windows program (Fahrenheit runs on Linux through Proton; the mod is not tested there)
[assembly: System.Runtime.Versioning.SupportedOSPlatform("windows6.1")]
