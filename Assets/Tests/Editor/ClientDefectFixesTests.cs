using System;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace LumiWorld.Tests.Editor
{
    [TestFixture]
    public class ClientDefectFixesTests
    {
        private string tempReviewRoot;

        [TearDown]
        public void TearDown()
        {
            if (!string.IsNullOrEmpty(tempReviewRoot) && Directory.Exists(tempReviewRoot))
            {
                try { Directory.Delete(tempReviewRoot, true); } catch { }
            }
            tempReviewRoot = null;
        }

        private static string GetOrCreateKey(string player, string reason, string scope)
            => (string)typeof(GemWallet).GetMethod("GetOrCreatePendingSpendKey", BindingFlags.NonPublic | BindingFlags.Static)
                .Invoke(null, new object[] { player, reason, scope });

        private static void ClearKey(string player, string reason, string scope)
            => typeof(GemWallet).GetMethod("ClearPendingSpendKey", BindingFlags.NonPublic | BindingFlags.Static)
                .Invoke(null, new object[] { player, reason, scope });

        private static bool IsRetryable(ApiError err)
            => (bool)typeof(GemWallet).GetMethod("IsRetryableSpendError", BindingFlags.NonPublic | BindingFlags.Static)
                .Invoke(null, new object[] { err });

        [Test]
        public void DEF_R_10_GemWallet_PersistsAndReusesIdempotencyKeyAcrossRetries()
        {
            string player = "test_def_r10_" + Guid.NewGuid().ToString("N");
            string reason = "lab_speedup";
            string scope = "speedup:0:a:b:r:600";

            try
            {
                string key1 = GetOrCreateKey(player, reason, scope);
                string key2 = GetOrCreateKey(player, reason, scope);
                string otherChamberKey = GetOrCreateKey(player, reason, "speedup:1:a:b:r:600");

                Assert.That(key1, Is.Not.Null.And.Not.Empty);
                Assert.That(key2, Is.EqualTo(key1), "Retry on same scope must reuse exact Idempotency-Key");
                Assert.That(otherChamberKey, Is.Not.EqualTo(key1), "Different chamber scope must have distinct key");

                Assert.That(IsRetryable(null), Is.True);
                Assert.That(IsRetryable(ApiError.Transport("timeout")), Is.True);
                Assert.That(IsRetryable(ApiError.FromResponse(503, "{}")), Is.True);
                Assert.That(IsRetryable(ApiError.FromResponse(400, "{\"code\":\"GEMS_NOT_ENOUGH\"}")), Is.False);

                ClearKey(player, reason, scope);
                string keyAfterClear = GetOrCreateKey(player, reason, scope);
                Assert.That(keyAfterClear, Is.Not.EqualTo(key1), "New transaction after clear must generate fresh key");
            }
            finally
            {
                ClearKey(player, reason, scope);
                ClearKey(player, reason, "speedup:1:a:b:r:600");
            }
        }

        [Test]
        public void DEF_R_14_CreationLabUI_SpeedUpScopeCapturesChamberAndRecipe()
        {
            var a = ScriptableObject.CreateInstance<CardData>();
            var b = ScriptableObject.CreateInstance<CardData>();
            var recipe = ScriptableObject.CreateInstance<BreedingRecipe>();
            try
            {
                a.cardID = "creature.fox";
                b.cardID = "creature.owl";
                recipe.name = "Recipe_Fox_Owl";
                var ch = new BreedingChamberState
                {
                    parentA = a,
                    parentB = b,
                    recipe = recipe,
                    totalSeconds = 3600f,
                    status = BreedingChamberState.Status.Incubating
                };

                string s0 = CreationLabUI.BuildSpeedUpIdempotencyScope(0, ch);
                string s1 = CreationLabUI.BuildSpeedUpIdempotencyScope(1, ch);
                Assert.That(s0, Is.EqualTo("speedup:0:creature.fox:creature.owl:Recipe_Fox_Owl:3600"));
                Assert.That(s1, Is.Not.EqualTo(s0));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(a);
                UnityEngine.Object.DestroyImmediate(b);
                UnityEngine.Object.DestroyImmediate(recipe);
            }
        }

        [Test]
        public void DEF_R_17_SaveSync_DetectsOversizedPayloadAnd413Refusal()
        {
            Assert.That(SaveSync.MaxSaveBytes, Is.EqualTo(1024 * 1024));
            Assert.That(SaveSync.IsPayloadOversized("{}"), Is.False);
            Assert.That(SaveSync.IsPayloadOversized(new string('a', SaveSync.MaxSaveBytes)), Is.False);
            Assert.That(SaveSync.IsPayloadOversized(new string('a', SaveSync.MaxSaveBytes + 1)), Is.True);

            Assert.That(SaveSync.IsSaveTooLargeError(ApiError.FromResponse(413, "{}")), Is.True);
            Assert.That(SaveSync.IsSaveTooLargeError(ApiError.FromResponse(400, "{\"code\":\"SAVE_TOO_LARGE\"}")), Is.True);
            Assert.That(SaveSync.IsSaveTooLargeError(ApiError.FromResponse(409, "{\"code\":\"SAVE_CONFLICT\"}")), Is.False);
            Assert.That(SaveSync.IsSaveTooLargeError(ApiError.Transport("offline")), Is.False);
            Assert.That(SaveSync.SaveTooLargeMessage, Does.Contain("1 MiB"));
        }

        [Test]
        public void DEF_R_18_SaveSync_GetLatestReviewFolderFindsPreservedBackup()
        {
            string player = "test_def_r18_" + Guid.NewGuid().ToString("N");
            tempReviewRoot = Path.Combine(Application.persistentDataPath, "SessionReview", "test_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempReviewRoot);
            File.WriteAllText(
                Path.Combine(tempReviewRoot, "review.json"),
                $"{{\"playerId\":\"{player}\",\"generation\":2,\"revision\":1,\"needsReview\":true}}");

            string found = SaveSync.GetLatestReviewFolder(player);
            Assert.That(Path.GetFullPath(found), Is.EqualTo(Path.GetFullPath(tempReviewRoot)));
            Assert.That(SaveSync.GetLatestReviewFolder("nonexistent_" + player), Is.Null);
        }
    }
}
