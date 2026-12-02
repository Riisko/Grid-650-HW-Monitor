// SPDX-License-Identifier: MPL-2.0
namespace GridMonitor;
static class Log {static readonly object gate=new();public static void Write(string message){try{lock(gate){var path=Path.Combine(Path.GetDirectoryName(Settings.PathName)!,"GridMonitor.log");Directory.CreateDirectory(Path.GetDirectoryName(path)!);if(File.Exists(path)&&new FileInfo(path).Length>1024*1024)File.Move(path,path+".old",true);File.AppendAllText(path,$"{DateTimeOffset.Now:O} {message}\r\n");}}catch{}}}
