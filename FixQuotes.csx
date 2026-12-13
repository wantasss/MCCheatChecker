using System;
using System.IO;

var filePath = @"C:\Users\Wanta\Desktop\MCCheatChecker\TamperGuard.cs";
var content = File.ReadAllText(filePath);
content = content.Replace("(kernel32.dll)", "(\"kernel32.dll\")");
content = content.Replace("(kernel32.dll,", "(\"kernel32.dll\",");
File.WriteAllText(filePath, content);
Console.WriteLine("Fixed DllImport quotes.");