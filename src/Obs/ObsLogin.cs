namespace Loupedeck.TeleprompterForLogiPlugin.Obs
{
    using System;
    using System.Security.Cryptography;
    using System.Text;

    /// <summary>
    /// The login steps in obs-websocket's protocol.md, "Creating an authentication string".
    /// </summary>
    internal static class ObsLogin
    {
        public static String Answer(String password, String salt, String challenge) => Hash(Hash(password + salt) + challenge);

        private static String Hash(String text) => Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
    }
}
