using System;
using System.Reflection;
using NUnit.Framework;

namespace TemporalEcho.Tests
{
    /// <summary>When a full-screen ad may follow a level, and when a phone counts as too slow.</summary>
    public sealed class AdsAndQualityTests
    {
        private const float LongAfter = 10000f;

        [Test]
        public void TheTutorialAndTheFirstLevelsNeverLeadToAnAd()
        {
            object schedule = NewSchedule(0f, 0);
            for (int i = 0; i < 5; i++)
            {
                for (int level = 0; level <= 3; level++)
                {
                    Assert.That(Complete(schedule, level, LongAfter), Is.False, "level " + level);
                }
            }

            Assert.That(Complete(schedule, 4, LongAfter), Is.False, "the first levels must not count either");
        }

        [Test]
        public void AFailedLevelShowsADueAdButDoesNotCount()
        {
            object schedule = NewSchedule(0f, 2);
            Assert.That(Call(schedule, "IsDue", 10, LongAfter), Is.False);
            Assert.That(Call(schedule, "IsDue", 10, LongAfter), Is.False, "asking must not count");

            schedule = NewSchedule(0f, 3);
            Assert.That(Call(schedule, "IsDue", 2, LongAfter), Is.False, "never in the first levels");
            Assert.That(Call(schedule, "IsDue", 10, LongAfter), Is.True);
        }

        [Test]
        public void EveryThirdLevelMayShowAnAd()
        {
            object schedule = NewSchedule(0f, 0);
            Assert.That(Complete(schedule, 4, LongAfter), Is.False);
            Assert.That(Complete(schedule, 5, LongAfter), Is.False);
            Assert.That(Complete(schedule, 6, LongAfter), Is.True);

            Call(schedule, "AdShown", LongAfter);
            Assert.That(Complete(schedule, 7, LongAfter * 2f), Is.False);
            Assert.That(Complete(schedule, 8, LongAfter * 2f), Is.False);
            Assert.That(Complete(schedule, 9, LongAfter * 2f), Is.True);
        }

        [Test]
        public void QuickLevelsWaitForTheMinimumTime()
        {
            object schedule = NewSchedule(100f, 2);
            Assert.That(Complete(schedule, 10, 100f + 149f), Is.False);
            Assert.That(Complete(schedule, 11, 100f + 151f), Is.True);
        }

        [Test]
        public void AnAdThatWasNotShownStaysDue()
        {
            object schedule = NewSchedule(0f, 2);
            Assert.That(Complete(schedule, 10, LongAfter), Is.True);
            Assert.That(Complete(schedule, 11, LongAfter), Is.True);
        }

        [Test]
        public void EveryOrdinaryBuildUsesGoogleTestAds()
        {
            object id = GameType("TimeClone.Ads.AdIds").GetField("Interstitial").GetValue(null);
            Assert.That(id, Is.EqualTo("ca-app-pub-3940256099942544/1033173712"));
        }

        [TestCase(65f, 90f, true)]
        [TestCase(80f, 90f, true)]
        [TestCase(89f, 90f, false)]
        [TestCase(59.5f, 60f, false)]
        [TestCase(45f, 60f, true)]
        public void QualityDropsOnlyWhenFramesAreMissed(float framesPerSecond, float target, bool tooSlow)
        {
            MethodInfo rule = GameType("AdaptiveQuality").GetMethod("IsTooSlow", BindingFlags.Public | BindingFlags.Static);
            Assert.That(rule.Invoke(null, new object[] { framesPerSecond, target }), Is.EqualTo(tooSlow));
        }

        private static object NewSchedule(float now, int completedLevels)
        {
            return Activator.CreateInstance(GameType("TimeClone.Ads.InterstitialSchedule"), now, completedLevels);
        }

        private static bool Complete(object schedule, int level, float now)
        {
            Call(schedule, "CompleteLevel", level);
            return (bool)Call(schedule, "IsDue", level, now);
        }

        private static object Call(object target, string method, params object[] arguments)
        {
            return target.GetType().GetMethod(method).Invoke(target, arguments);
        }

        private static Type GameType(string name)
        {
            return Type.GetType(name + ", Assembly-CSharp", true);
        }
    }
}
