// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Text.Json;
namespace GridMonitor;
sealed class Settings {
    public string Theme {get;set;}="System"; public bool ShowUnavailable {get;set;} public int WindowWidth {get;set;}=920; public int WindowHeight {get;set;}=850; public int? WindowX {get;set;} public int? WindowY {get;set;} public string Port {get;set;}=""; public string Mode {get;set;}="Off"; public string Text {get;set;}="HELLO WORLD"; public bool LegacyClock {get;set;} public bool Fahrenheit {get;set;} public bool StartWithWindows {get;set;} public int HttpPort {get;set;}=8085; public bool MinimizeToTray {get;set;} public bool CloseToTray {get;set;} public bool StartMinimized {get;set;} public Dictionary<string,string> Aliases {get;set;}=new();
    public static readonly string PathName=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"GridMonitor","settings.json");
    public static Settings Load(){try{return JsonSerializer.Deserialize<Settings>(File.ReadAllText(PathName))??new();}catch{return new();}}
    public void Save(){Directory.CreateDirectory(Path.GetDirectoryName(PathName)!);var temp=PathName+".tmp";File.WriteAllText(temp,JsonSerializer.Serialize(this,new JsonSerializerOptions{WriteIndented=true}));File.Move(temp,PathName,true);}
}
