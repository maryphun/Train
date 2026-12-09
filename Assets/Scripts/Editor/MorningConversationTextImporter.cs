using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;

/// <summary>Keeps the MainMenu text asset current when the scenario export changes.</summary>
internal sealed class MorningConversationTextImporter : AssetPostprocessor
{
    private const string SourcePath = "Assets/Dialogues/GeneratedDialogue.yarn";
    private const string OutputPath = "Assets/Dialogues/MorningConversationText.txt";
    private static readonly Regex DailySections = new Regex(
        @"^title:[ \t]*Conversation_Day\d+(?:_[A-Z0-9]+)*[ \t]*\r?\n.*?^===[ \t]*(?=\r?$)",
        RegexOptions.Multiline | RegexOptions.Singleline | RegexOptions.CultureInvariant);

    private static void OnPostprocessAllAssets(string[] importedAssets, string[] deletedAssets,
        string[] movedAssets, string[] movedFromAssetPaths)
    {
        if (!importedAssets.Contains(SourcePath) && !movedAssets.Contains(SourcePath))
            return;

        string source = File.ReadAllText(SourcePath);
        string text = string.Join("\n\n", DailySections.Matches(source).Cast<Match>()
            .Select(section => section.Value.Replace("\r\n", "\n"))) + "\n";
        if (File.Exists(OutputPath) && string.Equals(File.ReadAllText(OutputPath), text, StringComparison.Ordinal))
            return;

        File.WriteAllText(OutputPath, text);
        AssetDatabase.ImportAsset(OutputPath);
    }
}
