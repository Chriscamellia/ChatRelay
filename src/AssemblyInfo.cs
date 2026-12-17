using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

// The standalone compiler otherwise opts into legacy .NET networking defaults.
[assembly: TargetFramework(".NETFramework,Version=v4.8")]
[assembly: AssemblyTitle("ChatRelay")]
[assembly: AssemblyProduct("ChatRelay")]
[assembly: AssemblyDescription("Local chat previews and thread handoff for Windows")]
[assembly: AssemblyCopyright("Copyright (c) 2026 ChatRelay contributors")]
[assembly: AssemblyVersion("0.6.1.0")]
[assembly: AssemblyFileVersion("0.6.1.0")]
[assembly: ComVisible(false)]
