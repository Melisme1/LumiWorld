using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;
using LumiWorld.Events.Mailbox;
using LumiWorld.Guardians;

namespace LumiWorld.Events.Giftcode
{
    [Serializable]
    public sealed class GiftcodeRedeemRequestDto
    {
        public string code;
    }

    [Serializable]
    public sealed class GiftcodeRewardDto
    {
        public string kind; // "Coins", "Food", "Card", "Guardian"
        public string itemId;
        public string displayLabel;
        public int amount = 1;
        public string iconPath;
    }

    [Serializable]
    public sealed class GiftcodeRedeemResponseDto
    {
        public bool ok;
        public string title;
        public string message;
        public List<GiftcodeRewardDto> rewards;
    }

    [Serializable]
    public sealed class GiftcodeSaveData
    {
        public List<string> RedeemedCodes = new List<string>();
    }

    /// <summary>
    /// Backend-server-ready Giftcode redemption manager:
    /// - Calls POST /api/v1/giftcodes/redeem when backend is online so BE can dynamically issue
    ///   any giftcode (including Celestial GOAT Guardian codes for reviewers/testers).
    /// - Chỉ dùng mã có sẵn (gồm REVIEWGOAT2026) khi không có server, mất mạng hoặc endpoint chưa có (404).
    ///   Server đã từ chối thì không cấp bằng mã có sẵn.
    /// - Delivers all rewards into PlayerMailboxState (Settings -> Account -> Mailbox).
    /// </summary>
    public static class GiftcodeState
    {
        private const string PrefPrefix = "LumiWorld.Giftcodes.v1.";
        private static string loadedKey = "";
        private static GiftcodeSaveData cached;

        private static string GetAccountPrefKey()
        {
            string u = !string.IsNullOrWhiteSpace(AuthSession.Username) ? AuthSession.Username.Trim().ToLowerInvariant() : "guest";
            return PrefPrefix + u;
        }

        private static GiftcodeSaveData Data
        {
            get
            {
                string key = GetAccountPrefKey();
                if (cached == null || !string.Equals(loadedKey, key, StringComparison.Ordinal))
                {
                    loadedKey = key;
                    cached = null;
                    string raw = PlayerPrefs.GetString(key, "");
                    if (!string.IsNullOrEmpty(raw))
                    {
                        try { cached = JsonUtility.FromJson<GiftcodeSaveData>(raw); }
                        catch { cached = null; }
                    }
                    if (cached == null) cached = new GiftcodeSaveData();
                    if (cached.RedeemedCodes == null) cached.RedeemedCodes = new List<string>();
                }
                return cached;
            }
        }

        private static void Save()
        {
            if (cached == null || string.IsNullOrEmpty(loadedKey)) return;
            PlayerPrefs.SetString(loadedKey, JsonUtility.ToJson(cached));
            PlayerPrefs.Save();
        }

        public static bool HasRedeemedLocally(string normalizedCode)
        {
            return Data.RedeemedCodes.Contains(normalizedCode);
        }

        private static void MarkRedeemedLocally(string normalizedCode)
        {
            if (!Data.RedeemedCodes.Contains(normalizedCode))
            {
                Data.RedeemedCodes.Add(normalizedCode);
                Save();
            }
        }

        private const int RequestTimeoutSeconds = 4;
        private static float busyUntil; // tự hết hạn nếu coroutine bị dừng do đổi scene

        public static void RedeemAsync(MonoBehaviour runner, string rawCode, Action<bool, string, List<MailAttachment>> onComplete)
        {
            string code = (rawCode ?? "").Trim().ToUpperInvariant();
            if (string.IsNullOrEmpty(code))
            {
                onComplete?.Invoke(false, "Please enter a valid Giftcode.", null);
                return;
            }
            if (HasRedeemedLocally(code))
            {
                onComplete?.Invoke(false, $"Giftcode '{code}' has already been redeemed on this account!", null);
                return;
            }

            if (Time.realtimeSinceStartup < busyUntil)
            {
                onComplete?.Invoke(false, "Still checking your last Giftcode. Please wait...", null);
                return;
            }

            if (runner == null) { TryRedeemLocalFallback(code, onComplete); return; }
            busyUntil = Time.realtimeSinceStartup + RequestTimeoutSeconds + 2f;
            runner.StartCoroutine(RedeemRoutine(code, (ok, message, atts) =>
            {
                busyUntil = 0f;
                onComplete?.Invoke(ok, message, atts);
            }));
        }

        private static IEnumerator RedeemRoutine(string code, Action<bool, string, List<MailAttachment>> onComplete)
        {
            // 1. Try Backend Server first (POST /api/v1/giftcodes/redeem) if server URL & token exist
            string baseUrl = ApiClient.BaseUrl;
            string account = GetAccountPrefKey();
            if (!string.IsNullOrEmpty(baseUrl) && AuthSession.IsLoggedIn)
            {
                string url = baseUrl.TrimEnd('/') + "/api/v1/giftcodes/redeem";
                string payload = JsonUtility.ToJson(new GiftcodeRedeemRequestDto { code = code });
                using (var req = new UnityWebRequest(url, "POST"))
                {
                    byte[] bodyRaw = Encoding.UTF8.GetBytes(payload);
                    req.uploadHandler = new UploadHandlerRaw(bodyRaw);
                    req.downloadHandler = new DownloadHandlerBuffer();
                    req.timeout = RequestTimeoutSeconds;
                    req.SetRequestHeader("Content-Type", "application/json");
                    if (!string.IsNullOrEmpty(AuthSession.AccessToken))
                        req.SetRequestHeader("Authorization", "Bearer " + AuthSession.AccessToken);

                    yield return req.SendWebRequest();

                    if (GetAccountPrefKey() != account) { onComplete?.Invoke(false, "Account changed. Please try again.", null); yield break; }
                    if (req.result != UnityWebRequest.Result.ConnectionError)
                    {
                        GiftcodeRedeemResponseDto resp = null;
                        try { resp = JsonUtility.FromJson<GiftcodeRedeemResponseDto>(req.downloadHandler.text); }
                        catch { resp = null; }

                        if (req.result == UnityWebRequest.Result.Success && resp != null && resp.ok && resp.rewards != null && resp.rewards.Count > 0)
                        {
                            var atts = ConvertServerRewards(resp.rewards);
                            MarkRedeemedLocally(code);
                            PlayerMailboxState.SendMail(
                                string.IsNullOrEmpty(resp.title) ? $"Giftcode: {code}" : resp.title,
                                string.IsNullOrEmpty(resp.message) ? "Thank you for playing LumiWorld!" : resp.message,
                                "LumiWorld Server",
                                atts);
                            onComplete?.Invoke(true, resp.title ?? $"Giftcode '{code}' Redeemed!", atts);
                            yield break;
                        }
                        // Server có trả lời: từ chối là từ chối. Chỉ 404 không kèm lời nhắn mới là endpoint chưa có.
                        bool hasMessage = resp != null && !resp.ok && !string.IsNullOrEmpty(resp.message);
                        if (hasMessage || req.responseCode != 404)
                        {
                            onComplete?.Invoke(false, hasMessage ? resp.message
                                : req.responseCode >= 500 ? "Server error. Please try again later." : $"Giftcode '{code}' was not accepted.", null);
                            yield break;
                        }
                    }
                }
            }

            // 2. Seamless local catalog fallback (for offline testing & built-in reviewer/demo codes)
            TryRedeemLocalFallback(code, onComplete);
        }

        private static List<MailAttachment> ConvertServerRewards(List<GiftcodeRewardDto> dtos)
        {
            var list = new List<MailAttachment>(dtos.Count);
            for (int i = 0; i < dtos.Count; i++)
            {
                var r = dtos[i];
                if (r == null) continue;
                MailAttachmentKind kind = MailAttachmentKind.Coins;
                if (string.Equals(r.kind, "Food", StringComparison.OrdinalIgnoreCase)) kind = MailAttachmentKind.Food;
                else if (string.Equals(r.kind, "Card", StringComparison.OrdinalIgnoreCase)) kind = MailAttachmentKind.Card;
                else if (string.Equals(r.kind, "Guardian", StringComparison.OrdinalIgnoreCase)) kind = MailAttachmentKind.Guardian;

                list.Add(new MailAttachment
                {
                    Kind = kind,
                    ItemId = r.itemId ?? "",
                    DisplayLabel = string.IsNullOrEmpty(r.displayLabel) ? r.itemId : r.displayLabel,
                    Amount = Mathf.Max(1, r.amount),
                    IconPath = r.iconPath ?? ""
                });
            }
            return list;
        }

        private static void TryRedeemLocalFallback(string code, Action<bool, string, List<MailAttachment>> onComplete)
        {
            List<MailAttachment> rewards = null;
            string mailTitle = $"Giftcode: {code}";

            switch (code)
            {
                case "REVIEWGOAT2026":
                    mailTitle = "Reviewer Pack · Celestial GOAT";
                    rewards = new List<MailAttachment>
                    {
                        new MailAttachment { Kind = MailAttachmentKind.Guardian, ItemId = IslandGuardianManager.GoatGuardianId, DisplayLabel = "Celestial GOAT", Amount = 1, IconPath = "Guardians/Goat_CardArt" },
                        new MailAttachment { Kind = MailAttachmentKind.Coins, DisplayLabel = "1,000 Coins", Amount = 1000 }
                    };
                    break;

                case "LUMI2026":
                    mailTitle = "LumiWorld 2026 Gift";
                    rewards = new List<MailAttachment>
                    {
                        new MailAttachment { Kind = MailAttachmentKind.Coins, DisplayLabel = "1,000 Coins", Amount = 1000 },
                        new MailAttachment { Kind = MailAttachmentKind.Card, ItemId = "rain", DisplayLabel = "Rain Card", Amount = 1 },
                        new MailAttachment { Kind = MailAttachmentKind.Card, ItemId = "spriglide", DisplayLabel = "Spriglide", Amount = 1 }
                    };
                    break;

                case "SPRINGGIFT":
                    mailTitle = "Spring Festival Gift";
                    rewards = new List<MailAttachment>
                    {
                        new MailAttachment { Kind = MailAttachmentKind.Coins, DisplayLabel = "500 Coins", Amount = 500 },
                        new MailAttachment { Kind = MailAttachmentKind.Food, ItemId = "resource.leafwood.raspberries", DisplayLabel = "x40 Food", Amount = 40 },
                        new MailAttachment { Kind = MailAttachmentKind.Card, ItemId = "leafwood", DisplayLabel = "Leafwood", Amount = 1 }
                    };
                    break;

                case "CAPSTONE2026":
                    mailTitle = "Capstone 2026 Appreciation";
                    rewards = new List<MailAttachment>
                    {
                        new MailAttachment { Kind = MailAttachmentKind.Coins, DisplayLabel = "1,500 Coins", Amount = 1500 },
                        new MailAttachment { Kind = MailAttachmentKind.Card, ItemId = "lotelle", DisplayLabel = "Lotelle", Amount = 1 },
                        new MailAttachment { Kind = MailAttachmentKind.Card, ItemId = "WindSweep", DisplayLabel = "Wind Sweep", Amount = 1 }
                    };
                    break;

                case "WELCOME500":
                    mailTitle = "Welcome Starter Gift";
                    rewards = new List<MailAttachment>
                    {
                        new MailAttachment { Kind = MailAttachmentKind.Coins, DisplayLabel = "500 Coins", Amount = 500 },
                        new MailAttachment { Kind = MailAttachmentKind.Card, ItemId = "fernkin", DisplayLabel = "Fernkin", Amount = 1 }
                    };
                    break;
            }

            if (rewards == null)
            {
                onComplete?.Invoke(false, $"Invalid or expired Giftcode '{code}'.", null);
                return;
            }

            if (HasRedeemedLocally(code))
            {
                onComplete?.Invoke(false, $"Giftcode '{code}' has already been redeemed on this account!", null);
                return;
            }
            MarkRedeemedLocally(code);
            PlayerMailboxState.SendMail(mailTitle, $"Redeemed with code {code}. Claim your rewards below!", "LumiWorld Events", rewards);
            onComplete?.Invoke(true, mailTitle, rewards);
        }
    }
}
