namespace Loupedeck.TeleprompterForLogiPlugin.Obs
{
    using System;
    using System.Text.Json;

    /// <summary>The settings we use from one Teleprompter source in OBS.</summary>
    internal sealed record Teleprompter(String Id, Double Speed, Boolean Paused, Boolean ShowSpeed, Double ScrollBy)
    {
        public const String Kind = "furtiveloki_teleprompter";
        public const Double MaxSpeed = 1000; // the script's own limit

        public static Teleprompter FromSettings(String id, JsonElement settings, Teleprompter defaults) => new(
            id,
            Math.Clamp(settings.GetNumber("speed") ?? defaults.Speed, 0, MaxSpeed),
            settings.GetBoolean("paused") ?? defaults.Paused,
            settings.GetBoolean("show_speed") ?? defaults.ShowSpeed,
            settings.GetNumber("scroll_by") ?? defaults.ScrollBy);
    }
}
