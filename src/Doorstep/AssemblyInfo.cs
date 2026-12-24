using System.Runtime.InteropServices;
using System.Windows;

[assembly: ThemeInfo(ResourceDictionaryLocation.None, ResourceDictionaryLocation.SourceAssembly)]

// Every native import is a Windows library, so none is ever looked up in the app folder.
[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
