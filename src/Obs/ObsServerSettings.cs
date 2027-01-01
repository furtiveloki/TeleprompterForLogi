namespace Loupedeck.TeleprompterForLogiPlugin.Obs
{
    using System;
    using System.IO;
    using System.Text.Json;

    /// <summary>
    /// How to reach OBS's websocket server, from OBS's own settings file. A class rather than a
    /// record, because a record's ToString would include the password.
    /// </summary>
    internal sealed class ObsServerSettings
    {
        // ApplicationData is %AppData% on Windows and ~/Library/Application Support on macOS
        public static readonly String DefaultPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "obs-studio", "plugin_config", "obs-websocket", "config.json");

        private ObsServerSettings(Boolean enabled, Int32 port, String password)
        {
            this.Enabled = enabled;
            this.Port = port;
            this.Password = password;
        }

        public Boolean Enabled { get; }

        public Int32 Port { get; }

        public String Password { get; }

        public override String ToString() => $"port {this.Port}, server {(this.Enabled ? "on" : "off")}";

        /// <summary>Returns null if the file is missing or can't be used.</summary>
        public static ObsServerSettings Read(String path)
        {
            try
            {
                return Parse(File.ReadAllText(path));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return null;
            }
        }

        public static ObsServerSettings Parse(String json)
        {
            try
            {
                using (var document = JsonDocument.Parse(json))
                {
                    return FromJson(document.RootElement);
                }
            }
            catch (JsonException)
            {
                return null;
            }
        }

        private static ObsServerSettings FromJson(JsonElement root)
        {
            if (root.GetBoolean("server_enabled") is not Boolean enabled
                || root.GetNumber("server_port") is not Double port
                || port is < 1 or > 65535
                || port != Math.Floor(port))
            {
                return null;
            }
            var password = root.TryGet("server_password", out _) ? root.GetText("server_password") : "";
            return password == null ? null : new ObsServerSettings(enabled, (Int32)port, password);
        }
    }
}
