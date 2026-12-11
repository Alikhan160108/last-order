using NUnit.Framework;
using UnityEngine;

namespace LastOrder.Tests
{
    public class GameSessionTests
    {
        [SetUp]
        public void Reset() => GameSession.NewGame();

        [Test]
        public void NewGameStartsClean()
        {
            Assert.IsTrue(GameSession.IsStarted);
            Assert.AreEqual(GameStage.Prologue, GameSession.Stage);
            Assert.AreEqual(GameSession.MaxHealth, GameSession.Health);
            Assert.AreEqual(0, GameSession.Pages);
            Assert.AreEqual(0, GameSession.Journal.Count);
            Assert.IsFalse(GameSession.ArabicaBurned);
        }

        [Test]
        public void JournalIgnoresDuplicates()
        {
            Assert.IsTrue(GameSession.AddJournal("a", "A", "text"));
            Assert.IsFalse(GameSession.AddJournal("a", "A", "text"));
            Assert.AreEqual(1, GameSession.Journal.Count);
            Assert.AreEqual(1, GameSession.UnreadJournal);
        }

        [Test]
        public void ClockStartsAt2340AndWrapsPastMidnight()
        {
            Assert.AreEqual("23:40:00", GameSession.ClockText());
            GameSession.ClockSeconds = 20 * 60 + 5;
            Assert.AreEqual("00:00:05", GameSession.ClockText());
        }

        [Test]
        public void CheckpointRestoresStateInMemory()
        {
            GameSession.Stage = GameStage.Act2;
            GameSession.Pages = 3;
            GameSession.Collected.Add("flag");
            GameSession.SaveCheckpoint();
            GameSession.Pages = 5;
            GameSession.Collected.Clear();
            GameSession.LoadCheckpoint();
            Assert.AreEqual(GameStage.Act2, GameSession.Stage);
            Assert.AreEqual(3, GameSession.Pages);
            Assert.IsTrue(GameSession.Has("flag"));
        }

        [Test]
        public void SaveJsonRoundTrip()
        {
            const string json = "{\"Scene\":\"Scene_Basement\",\"Stage\":2,\"Health\":64.0,\"Caffeine\":12.0,\"Clock\":300.0," +
                                "\"Beans\":2,\"Pages\":4,\"Labels\":3,\"BeansEaten\":1,\"Key\":true,\"Drink\":false,\"Register\":true," +
                                "\"Lights\":true,\"Burned\":true,\"Spawn\":\"Spawn_Stairs\",\"Collected\":[\"talk_regular\",\"page_3\"]," +
                                "\"Journal\":[{\"id\":\"note_vera\",\"title\":\"Записка\",\"text\":\"Саша!\"}]}";
            Assert.IsTrue(GameSession.ImportCheckpoint(json, out string scene));
            Assert.AreEqual(Scenes.Basement, scene);
            Assert.AreEqual(GameStage.Act2, GameSession.Stage);
            Assert.AreEqual(64f, GameSession.Health);
            Assert.AreEqual(4, GameSession.Pages);
            Assert.IsTrue(GameSession.HasBasementKey);
            Assert.IsTrue(GameSession.ArabicaBurned);
            Assert.AreEqual("Spawn_Stairs", GameSession.SpawnPoint);
            Assert.IsTrue(GameSession.Has("page_3"));
            Assert.AreEqual(1, GameSession.Journal.Count);
            Assert.AreEqual("Записка", GameSession.Journal[0].title);

            string exported = GameSession.ExportCheckpoint();
            GameSession.NewGame();
            Assert.IsTrue(GameSession.ImportCheckpoint(exported, out scene));
            Assert.AreEqual(4, GameSession.Pages);
            Assert.AreEqual(Scenes.Basement, scene);
        }

        [TestCase("")]
        [TestCase("not json")]
        [TestCase("{\"Scene\":\"Scene_MainMenu\",\"Stage\":1}")]
        [TestCase("{\"Stage\":1}")]
        public void BrokenSavesAreRejected(string json)
        {
            GameSession.Pages = 2;
            Assert.IsFalse(GameSession.ImportCheckpoint(json, out string scene));
            Assert.IsNull(scene);
            Assert.AreEqual(2, GameSession.Pages);
        }
    }

    public class StoryTests
    {
        [SetUp]
        public void Reset() => GameSession.NewGame();

        [Test]
        public void EndingPriority()
        {
            Assert.AreEqual(Ending.LastOrder, Story.ChooseEnding());
            GameSession.BeansEaten = GameSession.AddictionLevel;
            Assert.AreEqual(Ending.NewRegular, Story.ChooseEnding());
            GameSession.ArabicaBurned = true;
            Assert.AreEqual(Ending.Ashes, Story.ChooseEnding());
        }

        [Test]
        public void ContentMatchesCounters()
        {
            Assert.AreEqual(GameSession.TotalPages, Story.RecipePages.Length);
            Assert.AreEqual(GameSession.TotalLabels, Story.ArabicaLabels.Length);
            foreach (GameStage stage in System.Enum.GetValues(typeof(GameStage)))
                Assert.AreEqual(2, Story.ChapterTitle(stage).Length);
        }

        [Test]
        public void EveryEndingHasTexts()
        {
            foreach (Ending e in System.Enum.GetValues(typeof(Ending)))
            {
                Assert.IsNotEmpty(Story.EndingTitle(e));
                Assert.IsNotEmpty(Story.EndingText(e));
                Assert.IsNotEmpty(Story.EndingDialogue(e));
                StringAssert.Contains($"Концовка {(int)e} из 3", Story.EndingFooter(e));
            }
        }

        [Test]
        public void NotesHaveUniqueIds()
        {
            var ids = new System.Collections.Generic.HashSet<string>();
            foreach (var n in Story.Notes) Assert.IsTrue(ids.Add(n.id), n.id);
            Assert.AreEqual("Дневник Аркадия", Story.Note("note_diary").title);
        }
    }

    public class FaceRigTests
    {
        [Test]
        public void BlinkCurveClosesOnceAndReopens()
        {
            Assert.AreEqual(0f, FaceRig.BlinkCurve(0f));
            Assert.AreEqual(0f, FaceRig.BlinkCurve(1f));
            Assert.AreEqual(1f, FaceRig.BlinkCurve(0.35f), 1e-4f);
            float prev = 0f;
            for (float p = 0f; p <= 0.35f; p += 0.01f)
            {
                float v = FaceRig.BlinkCurve(p);
                Assert.GreaterOrEqual(v, prev - 1e-5f);
                prev = v;
            }
            for (float p = 0f; p <= 1f; p += 0.01f)
                Assert.That(FaceRig.BlinkCurve(p), Is.InRange(0f, 1f));
        }

        [Test]
        public void MouthApproachesTargetWithoutOvershoot()
        {
            float m = 0f;
            for (int i = 0; i < 10; i++)
            {
                float next = FaceRig.Approach(m, 1f, 30f, 1f / 60f);
                Assert.Greater(next, m);
                Assert.LessOrEqual(next, 1f);
                m = next;
            }
            Assert.Greater(m, 0.9f);
            Assert.AreEqual(1f, FaceRig.Approach(1f, 1f, 30f, 0.1f), 1e-6f);
        }

        [Test]
        public void GazeIgnoresTargetsBehind()
        {
            var g = FaceRig.ClampGaze(Vector3.forward, Vector3.back, 55f, 26f);
            Assert.AreEqual(0f, Vector3.Angle(g, Vector3.forward), 1e-3f);
        }

        [Test]
        public void GazeFollowsSmallOffsetsAndClampsLargeOnes()
        {
            var small = Quaternion.Euler(0f, 10f, 0f) * Vector3.forward;
            Assert.AreEqual(10f, Vector3.Angle(FaceRig.ClampGaze(Vector3.forward, small * 3f, 55f, 26f), Vector3.forward), 0.01f);
            var wide = Quaternion.Euler(0f, 45f, 0f) * Vector3.forward;
            Assert.AreEqual(26f, Vector3.Angle(FaceRig.ClampGaze(Vector3.forward, wide, 55f, 26f), Vector3.forward), 0.01f);
        }
    }

    public class MonsterMotionTests
    {
        [Test]
        public void ArmsArePulledToTheBody()
        {
            var splayed = new Vector3(0.8f, -0.6f, 0f) * 0.5f;
            var shaped = MonsterMutation.ShapeArm(splayed, 1f, 0.14f, 0.55f);
            Assert.AreEqual(0.5f, shaped.magnitude, 1e-4f);
            Assert.Less(shaped.normalized.x, 0.2f);
            Assert.Less(shaped.y, 0f);

            var left = MonsterMutation.ShapeArm(new Vector3(-0.8f, -0.6f, 0f), -1f, 0.14f, 0.55f);
            Assert.Greater(left.normalized.x, -0.2f);
        }

        [Test]
        public void InwardArmsAreKept()
        {
            var hanging = new Vector3(-0.05f, -1f, 0f);
            var shaped = MonsterMutation.ShapeArm(hanging, 1f, 0.14f, 0.55f).normalized;
            Assert.AreEqual(-0.05f, shaped.x, 0.02f);
        }

        [Test]
        public void StutterFreezesBrieflyAndAlwaysResumes()
        {
            for (float roll = 0f; roll <= 1f; roll += 0.05f)
            {
                float next = MonsterMutation.NextStutter(0.05f, roll, out float hold);
                Assert.GreaterOrEqual(next, 0.95f);
                Assert.Greater(hold, 0.5f);

                float moving = MonsterMutation.NextStutter(1f, roll, out hold);
                Assert.Greater(hold, 0.1f);
                if (moving < 0.5f) Assert.Less(hold, 0.4f);
            }
        }
    }

    public class MusicTests
    {
        [Test]
        public void ChaseLayerOnlyWhenChasingNearby()
        {
            Assert.AreEqual(0f, MusicDirector.ChaseTarget(false, 2f, 16f));
            Assert.AreEqual(1f, MusicDirector.ChaseTarget(true, 2f, 16f));
            Assert.AreEqual(0f, MusicDirector.ChaseTarget(true, 30f, 16f));
        }

        [Test]
        public void SilenceWhenMonsterIsQuietAndClose()
        {
            Assert.AreEqual(1f, MusicDirector.SilenceTarget(false, true, 2f, 7f));
            Assert.AreEqual(0f, MusicDirector.SilenceTarget(true, true, 2f, 7f));
            Assert.AreEqual(0f, MusicDirector.SilenceTarget(false, false, 2f, 7f));
            Assert.AreEqual(0f, MusicDirector.SilenceTarget(false, true, 20f, 7f));
        }
    }

    public class SafeTests
    {
        [Test]
        public void KeypadAcceptsOnlyFourDigits()
        {
            string code = "";
            foreach (int d in new[] { 2, 3, 4, 0, 9 }) code = KeypadUI.Append(code, d, 4);
            Assert.AreEqual("2340", code);
            Assert.AreEqual("1", KeypadUI.Append("1", 12, 4));
            Assert.AreEqual("1", KeypadUI.Append("1", -1, 4));
        }

        [Test]
        public void KeypadShowsEmptySlots()
        {
            Assert.AreEqual("_ _ _ _", KeypadUI.Format("", 4));
            Assert.AreEqual("2 3 _ _", KeypadUI.Format("23", 4));
            Assert.AreEqual("2 3 4 0", KeypadUI.Format("2340", 4));
        }

        [Test]
        public void SafeCodeMustMatchExactly()
        {
            Assert.IsTrue(CodeSafe.Matches("2340", "2340"));
            Assert.IsFalse(CodeSafe.Matches("234", "2340"));
            Assert.IsFalse(CodeSafe.Matches("0432", "2340"));
            Assert.IsFalse(CodeSafe.Matches("", ""));
        }

        [Test]
        public void ClockShowsTheSafeCode()
        {
            StringAssert.Contains("23:40", Story.GrandfatherClock);
            StringAssert.Contains("часах", Story.Note("note_vera").text);
        }
    }

    public class SettingsTests
    {
        [Test]
        public void QualityLevelsAreOrdered()
        {
            Assert.AreEqual(3, GameSettings.QualityNames.Length);
            Assert.Less(GameSettings.RenderScaleFor(0), GameSettings.RenderScaleFor(1));
            Assert.LessOrEqual(GameSettings.RenderScaleFor(1), GameSettings.RenderScaleFor(2));
            Assert.Less(GameSettings.ShadowDistanceFor(0), GameSettings.ShadowDistanceFor(2));
        }
    }

    public class NightTwoTests
    {
        [SetUp]
        public void Reset()
        {
            GameSession.NewGame();
            GameSession.Stage = GameStage.Night2;
        }

        [Test]
        public void SecondNightSitsBetweenBasementAndFinale()
        {
            Assert.Less(GameStage.Act2, GameStage.Night2);
            Assert.Less(GameStage.Night2, GameStage.Finale);
            Assert.AreEqual("Вторая ночь", Story.ChapterTitle(GameStage.Night2)[1]);
            Assert.AreEqual("ГЛАВА 4", Story.ChapterTitle(GameStage.Finale)[0]);
            Assert.AreEqual(4, Story.NightTwoIntro.Length);
        }

        [Test]
        public void ObjectiveFollowsProgress()
        {
            StringAssert.Contains("предохранители: 0/3", NightTwo.Objective());
            StringAssert.Contains("Молоко: нет", NightTwo.Objective());
            GameSession.Fuses = NightTwo.TotalFuses;
            StringAssert.Contains("Вставь предохранители", NightTwo.Objective());
            GameSession.Collected.Add(NightTwo.Sugar);
            StringAssert.Contains("нужна плита и свет", NightTwo.Objective());
            GameSession.Collected.Add(NightTwo.PowerFlag);
            StringAssert.Contains("Свет: есть", NightTwo.Objective());
            StringAssert.Contains("свари на плите", NightTwo.Objective());
        }

        [Test]
        public void ReadyNeedsPowerAndAllIngredients()
        {
            Assert.IsFalse(NightTwo.Ready);
            GameSession.Collected.Add(NightTwo.Milk);
            GameSession.Collected.Add(NightTwo.Salt);
            GameSession.Collected.Add(NightTwo.Syrup);
            Assert.IsFalse(NightTwo.Ready);
            GameSession.Collected.Add(NightTwo.PowerFlag);
            Assert.IsTrue(NightTwo.Ready);
        }

        [Test]
        public void FusesSurviveSaveAndLoad()
        {
            GameSession.Fuses = 2;
            GameSession.Collected.Add(NightTwo.PowerFlag);
            GameSession.SaveCheckpoint();
            string json = GameSession.ExportCheckpoint();
            GameSession.NewGame();
            GameSession.Fuses = 0;
            GameSession.LoadCheckpoint();
            Assert.AreEqual(2, GameSession.Fuses);
            Assert.AreEqual(GameStage.Night2, GameSession.Stage);
            Assert.IsTrue(NightTwo.PowerOn);
            StringAssert.Contains("\"Fuses\":2", json);
        }

        [Test]
        public void StageGroupsShowOnlyInTheirRange()
        {
            Assert.IsFalse(StageGroup.Visible(GameStage.Act1, GameStage.Night2, GameStage.Finale));
            Assert.IsTrue(StageGroup.Visible(GameStage.Night2, GameStage.Night2, GameStage.Finale));
            Assert.IsTrue(StageGroup.Visible(GameStage.Finale, GameStage.Night2, GameStage.Finale));
        }

        [Test]
        public void ShardsAreQuietOnlyWhenCrouching()
        {
            Assert.AreEqual(2f, NoiseTrap.RadiusFor(true, 11f, 2f));
            Assert.AreEqual(11f, NoiseTrap.RadiusFor(false, 11f, 2f));
        }

        [Test]
        public void SecondNightNotesExist()
        {
            foreach (var id in new[] { "note_vera_letter", "note_lida", "note_delivery" })
                Assert.IsNotEmpty(Story.Note(id).text, id);
            StringAssert.Contains("молоко", Story.Note("note_lida").text);
        }
    }

    public class VoiceTests
    {
        static System.Collections.Generic.IEnumerable<DialogueLine[]> AllDialogue()
        {
            yield return Story.RegularPrologue;
            yield return Story.RegularRepeat;
            yield return Story.PhoneCall;
            yield return Story.Voicemail;
            yield return Story.Tape;
            yield return Story.SupplierCall;
            yield return Story.SupplierVoicemail;
            foreach (Ending e in System.Enum.GetValues(typeof(Ending))) yield return Story.EndingDialogue(e);
        }

        [Test]
        public void EverySpeakerHasAVoice()
        {
            foreach (var lines in AllDialogue())
                foreach (var line in lines)
                    Assert.IsNotNull(Voices.KeyFor(line.speaker), line.speaker);
        }

        [Test]
        public void VoiceClipsAreGenerated()
        {
            foreach (var key in new[] { "Sasha", "Arkady", "ArkadyTape", "Regular", "Vera", "Machine", "Supplier" })
            {
                var clips = Voices.Clips(key);
                Assert.GreaterOrEqual(clips.Length, 8, key);
                foreach (var c in clips) Assert.Less(c.length, 1.2f, key);
            }
        }

        [Test]
        public void PunctuationMakesPauses()
        {
            Assert.Greater(Voices.PauseAfter('.'), Voices.PauseAfter(','));
            Assert.Greater(Voices.PauseAfter(','), 0f);
            Assert.AreEqual(0f, Voices.PauseAfter('а'));
            Assert.Greater(Voices.CharsPerSyllable("Regular"), Voices.CharsPerSyllable("Sasha"));
        }
    }
}
