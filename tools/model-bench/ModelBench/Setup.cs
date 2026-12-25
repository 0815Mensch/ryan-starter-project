using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace ModelBench;

public sealed partial record Setup(Model Writer, Model? Reviewer, bool HasSkills)
{
    private const string SkillsWord = "skills";

    public string FolderName
    {
        get
        {
            var text = ToString();
            var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)))[..6];
            return $"{UnsafeCharacters().Replace(text, "-")}-{hash}";
        }
    }

    public static Setup Parse(string text)
    {
        var parts = text.Split(',').ToList();
        var hasSkills = parts.Count > 1 && parts[^1] == SkillsWord;
        if (hasSkills)
        {
            parts.RemoveAt(parts.Count - 1);
        }

        if (parts.Count > 2 || parts.Contains(SkillsWord))
        {
            throw new FormatException($"'{text}' is not writer[,reviewer][,skills].");
        }

        var models = parts.Select(Model.Parse).ToList();
        return new Setup(models[0], models.ElementAtOrDefault(1), hasSkills);
    }

    public override string ToString()
    {
        var parts = new[] { Writer.ToString(), Reviewer?.ToString(), HasSkills ? SkillsWord : null };
        return string.Join(',', parts.OfType<string>());
    }

    [GeneratedRegex("[^A-Za-z0-9.-]+", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex UnsafeCharacters();
}
