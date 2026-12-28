using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using Oxide.Core;
using Oxide.Game.Rust.Cui;
using UnityEngine;

namespace Oxide.Plugins
{
    [Info("BerriesOwnerAuth", "HyperX", "1.0.0")]
    [Description("Session password authentication for the Berries OP panel and loadout manager")]
    public class BerriesOwnerAuth : RustPlugin
    {
        private const string UiName = "BerriesOwnerAuth.UI";
        private const int PasswordIterations = 120000;
        private const int PasswordBytes = 32;
        private const int MaxAttempts = 5;
        private const float LockoutSeconds = 120f;

        private class AuthConfig
        {
            public string Salt = "";
            public string PasswordHash = "";
        }

        private AuthConfig _config;
        private readonly HashSet<ulong> _authorized = new HashSet<ulong>();
        private readonly Dictionary<ulong, int> _failedAttempts = new Dictionary<ulong, int>();
        private readonly Dictionary<ulong, float> _blockedUntil = new Dictionary<ulong, float>();
        private readonly Dictionary<ulong, string> _pendingTarget = new Dictionary<ulong, string>();

        protected override void LoadDefaultConfig()
        {
            _config = new AuthConfig();
            Config.WriteObject(_config, true);
        }

        protected override void LoadConfig()
        {
            base.LoadConfig();
            try
            {
                _config = Config.ReadObject<AuthConfig>();
                if (_config == null)
                    _config = new AuthConfig();
            }
            catch (Exception ex)
            {
                PrintWarning("Не удалось прочитать конфигурацию BerriesOwnerAuth: " + ex.Message);
                _config = new AuthConfig();
            }
        }

        protected override void SaveConfig()
        {
            Config.WriteObject(_config, true);
        }

        private void Init()
        {
            if (_config == null)
                _config = new AuthConfig();

            if (string.IsNullOrEmpty(_config.Salt) || string.IsNullOrEmpty(_config.PasswordHash))
                GeneratePassword();
        }

        private string GenerateRandomPassword()
        {
            const string alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnopqrstuvwxyz23456789";
            char[] chars = new char[20];
            byte[] random = new byte[chars.Length];

            using (var rng = new RNGCryptoServiceProvider())
                rng.GetBytes(random);

            for (int i = 0; i < chars.Length; i++)
                chars[i] = alphabet[random[i] % alphabet.Length];

            return new string(chars);
        }

        private byte[] DeriveHash(string password, byte[] salt)
        {
            using (var derive = new Rfc2898DeriveBytes(password, salt, PasswordIterations))
                return derive.GetBytes(PasswordBytes);
        }

        private void GeneratePassword()
        {
            string password = GenerateRandomPassword();
            byte[] salt = new byte[16];

            using (var rng = new RNGCryptoServiceProvider())
                rng.GetBytes(salt);

            _config.Salt = Convert.ToBase64String(salt);
            _config.PasswordHash = Convert.ToBase64String(DeriveHash(password, salt));
            SaveConfig();

            _authorized.Clear();
            _failedAttempts.Clear();
            _blockedUntil.Clear();
            _pendingTarget.Clear();

            PrintWarning("============================================================");
            PrintWarning("BERRIES OWNER PASSWORD CREATED. SAVE THIS PASSWORD NOW:");
            PrintWarning(password);
            PrintWarning("Password is shown only during first setup or berriesauth.reset.");
            PrintWarning("Server console only: berriesauth.reset generates a new password.");
            PrintWarning("============================================================");
        }

        private bool VerifyPassword(string supplied)
        {
            if (string.IsNullOrEmpty(supplied) || string.IsNullOrEmpty(_config.Salt) ||
                string.IsNullOrEmpty(_config.PasswordHash))
                return false;

            byte[] salt;
            byte[] expected;

            try
            {
                salt = Convert.FromBase64String(_config.Salt);
                expected = Convert.FromBase64String(_config.PasswordHash);
            }
            catch
            {
                return false;
            }

            byte[] actual = DeriveHash(supplied, salt);
            if (actual.Length != expected.Length)
                return false;

            int difference = 0;
            for (int i = 0; i < actual.Length; i++)
                difference |= actual[i] ^ expected[i];

            return difference == 0;
        }

        private bool IsLockedOut(ulong userId)
        {
            float until;
            if (!_blockedUntil.TryGetValue(userId, out until))
                return false;

            if (Time.realtimeSinceStartup < until)
                return true;

            _blockedUntil.Remove(userId);
            _failedAttempts.Remove(userId);
            return false;
        }

        [HookMethod("IsAuthenticated")]
        public bool IsAuthenticated(BasePlayer player)
        {
            return player != null && player.IsConnected && _authorized.Contains(player.userID);
        }

        [HookMethod("OpenPrompt")]
        public void OpenPrompt(BasePlayer player, string target)
        {
            if (player == null || !player.IsConnected)
                return;

            if (target != "op" && target != "loadouts")
                return;

            if (IsAuthenticated(player))
            {
                Interface.CallHook("OnBerriesOwnerAuthenticated", player, target);
                return;
            }

            if (IsLockedOut(player.userID))
            {
                SendReply(player, "Слишком много неверных попыток. Попробуй позже.");
                return;
            }

            _pendingTarget[player.userID] = target;
            DrawPrompt(player, "");
        }

        private void DrawPrompt(BasePlayer player, string message)
        {
            CuiHelper.DestroyUi(player, UiName);

            var ui = new CuiElementContainer();

            ui.Add(new CuiPanel
            {
                Image = { Color = "0.025 0.027 0.032 0.98" },
                RectTransform = { AnchorMin = "0.34 0.34", AnchorMax = "0.66 0.66" },
                CursorEnabled = true
            }, "Overlay", UiName);

            ui.Add(new CuiLabel
            {
                Text = { Text = "BERRIES OWNER ACCESS", FontSize = 20, Align = TextAnchor.MiddleCenter, Color = "1 1 1 1" },
                RectTransform = { AnchorMin = "0.05 0.75", AnchorMax = "0.95 0.94" }
            }, UiName);

            ui.Add(new CuiLabel
            {
                Text = { Text = "Введи пароль и нажми ENTER", FontSize = 13, Align = TextAnchor.MiddleCenter, Color = "0.8 0.82 0.85 1" },
                RectTransform = { AnchorMin = "0.05 0.61", AnchorMax = "0.95 0.75" }
            }, UiName);

            ui.Add(new CuiElement
            {
                Name = UiName + ".Password",
                Parent = UiName,
                Components =
                {
                    new CuiInputFieldComponent
                    {
                        Text = "",
                        FontSize = 18,
                        Align = TextAnchor.MiddleCenter,
                        Color = "1 1 1 1",
                        CharsLimit = 64,
                        Command = "berriesauth.submit",
                        IsPassword = true,
                        NeedsKeyboard = true
                    },
                    new CuiRectTransformComponent
                    {
                        AnchorMin = "0.08 0.37",
                        AnchorMax = "0.92 0.58"
                    }
                }
            });

            if (!string.IsNullOrEmpty(message))
            {
                ui.Add(new CuiLabel
                {
                    Text = { Text = message, FontSize = 12, Align = TextAnchor.MiddleCenter, Color = "1 0.35 0.35 1" },
                    RectTransform = { AnchorMin = "0.05 0.20", AnchorMax = "0.95 0.34" }
                }, UiName);
            }

            ui.Add(new CuiButton
            {
                Button = { Command = "berriesauth.close", Color = "0.35 0.08 0.09 1" },
                RectTransform = { AnchorMin = "0.35 0.06", AnchorMax = "0.65 0.18" },
                Text = { Text = "ЗАКРЫТЬ", FontSize = 13, Align = TextAnchor.MiddleCenter }
            }, UiName);

            CuiHelper.AddUi(player, ui);
        }

        [ConsoleCommand("berriesauth.submit")]
        private void CmdSubmit(ConsoleSystem.Arg arg)
        {
            BasePlayer player = arg.Player();
            if (player == null || !player.IsConnected || !_pendingTarget.ContainsKey(player.userID))
                return;

            if (IsLockedOut(player.userID))
            {
                CuiHelper.DestroyUi(player, UiName);
                SendReply(player, "Слишком много неверных попыток. Попробуй позже.");
                return;
            }

            string supplied = arg.Args != null && arg.Args.Length > 0 ? arg.Args[0] : "";

            if (!VerifyPassword(supplied))
            {
                int attempts;
                _failedAttempts.TryGetValue(player.userID, out attempts);
                attempts++;
                _failedAttempts[player.userID] = attempts;

                if (attempts >= MaxAttempts)
                {
                    _blockedUntil[player.userID] = Time.realtimeSinceStartup + LockoutSeconds;
                    _pendingTarget.Remove(player.userID);
                    CuiHelper.DestroyUi(player, UiName);
                    SendReply(player, "Слишком много неверных попыток. Доступ временно заблокирован на 2 минуты.");
                    return;
                }

                DrawPrompt(player, "Неверный пароль. Осталось попыток: " + (MaxAttempts - attempts));
                return;
            }

            string target = _pendingTarget[player.userID];
            _pendingTarget.Remove(player.userID);
            _failedAttempts.Remove(player.userID);
            _blockedUntil.Remove(player.userID);
            _authorized.Add(player.userID);
            CuiHelper.DestroyUi(player, UiName);

            SendReply(player, "Пароль принят. Доступ открыт до отключения от сервера.");
            Interface.CallHook("OnBerriesOwnerAuthenticated", player, target);
        }

        [ConsoleCommand("berriesauth.close")]
        private void CmdClose(ConsoleSystem.Arg arg)
        {
            BasePlayer player = arg.Player();
            if (player == null)
                return;

            _pendingTarget.Remove(player.userID);
            CuiHelper.DestroyUi(player, UiName);
        }

        [ConsoleCommand("berriesauth.reset")]
        private void CmdReset(ConsoleSystem.Arg arg)
        {
            if (arg.Player() != null)
                return;

            GeneratePassword();
        }

        private void OnPlayerDisconnected(BasePlayer player, string reason)
        {
            if (player == null)
                return;

            _authorized.Remove(player.userID);
            _failedAttempts.Remove(player.userID);
            _blockedUntil.Remove(player.userID);
            _pendingTarget.Remove(player.userID);
            CuiHelper.DestroyUi(player, UiName);
        }

        private void Unload()
        {
            foreach (BasePlayer player in BasePlayer.activePlayerList)
                CuiHelper.DestroyUi(player, UiName);

            _authorized.Clear();
            _pendingTarget.Clear();
            _failedAttempts.Clear();
            _blockedUntil.Clear();
        }
    }
}