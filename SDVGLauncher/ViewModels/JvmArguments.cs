using System;
using System.Collections.Generic;
using System.Text;

namespace SDVGLauncher.ViewModels;

public partial class MainViewModel
{
    internal static IReadOnlyList<string> ParseJvmArguments(string? source)
    {
        var result = new List<string>();
        var token = new StringBuilder();
        bool quoted = false;
        foreach (var character in source ?? "")
        {
            if (character == '"') { quoted = !quoted; continue; }
            if (!quoted && char.IsWhiteSpace(character))
            {
                if (token.Length > 0) { result.Add(token.ToString()); token.Clear(); }
            }
            else token.Append(character);
        }
        if (quoted) throw new ArgumentException("В аргументах JVM не закрыта двойная кавычка.");
        if (token.Length > 0) result.Add(token.ToString());
        return result;
    }
}
