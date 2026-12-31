using System.Globalization;
using System.Text.Json;
using Triforge.Api;

namespace EnhancedInventory;

/// <summary>
/// Local-only language switch for the prototype. The English source strings remain the fallback/default;
/// the game API used by this snapshot does not expose the player's current UI language.
/// </summary>
internal static class PrototypeText
{
    internal const string EnvironmentSwitch = "TRIFORGE_ENHANCEDINVENTORY_ZH";

    private static IReadOnlyDictionary<string, string> s_translations = new Dictionary<string, string>();
    private static bool s_chinese;

    internal static void Initialize(ModContext context)
    {
        s_chinese = Environment.GetEnvironmentVariable(EnvironmentSwitch) == "1";
        s_translations = new Dictionary<string, string>();
        if (!s_chinese)
            return;

        try
        {
            var json = File.ReadAllText(context.PathOf(Path.Combine("Content", "zh-CN.json")));
            s_translations = JsonSerializer.Deserialize<Dictionary<string, string>>(json)
                ?? new Dictionary<string, string>();
        }
        catch (Exception ex)
        {
            s_chinese = false;
            context.LogWarning($"Local prototype translations could not be loaded; English UI stays active: {ex.Message}");
        }
    }

    internal static string Get(string english) =>
        s_chinese && s_translations.TryGetValue(english, out var translated) ? translated : english;

    internal static string BottleName(int number)
    {
        // Look up the untranslated template first; only then fill the bottle.Number placeholder.
        string format = Get("Bottle {Bottle}");
        return format.Replace("{Bottle}", number.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal);
    }
}
