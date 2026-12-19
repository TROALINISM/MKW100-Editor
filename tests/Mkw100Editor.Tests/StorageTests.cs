using System;
using System.IO;
using System.Linq;
using Mkw100Editor.Model;
using Mkw100Editor.Storage;

namespace Mkw100Editor.Tests
{
    internal static class StorageTests
    {
        public static void ProfilesRoundTrip()
        {
            var state = new LightingState { Effect = EffectId.Stacking, Brightness = 2 };
            state.Active.Speed = 1;
            state.Active.Direction = Direction.Right;
            state.Active.Colors[3] = new Rgb(9, 8, 7);
            state.SettingsOf(EffectId.Wave).Direction = Direction.Up;
            for (int i = 0; i < state.Keys.Length; i++) state.Keys[i] = new Rgb((byte)i, 2, 3);
            Check.True(state.SameAs(ProfileFormat.Parse(ProfileFormat.Serialize(state))), "same lighting");
        }

        public static void ReadsProfilesOfTheOldProgram()
        {
            LightingState state = ProfileFormat.Parse(
                "{\"colors\":[\"#000000\",\"#FF8000\"],\"effect\":8,\"speed\":2,\"direction\":0,\"brightness\":4," +
                "\"effectColors\":[\"1,2,3\",\"4,5,6\",\"7,8,9\",\"10,11,12\",\"13,14,15\"]}");
            Check.Equal(EffectId.Stacking, state.Effect, "effect");
            Check.Equal(2, state.Active.Speed, "speed");
            Check.Equal(4, state.Brightness, "brightness");
            Check.Equal(Direction.Right, state.Active.Direction, "direction");
            Check.Equal(new Rgb(13, 14, 15), state.Active.Colors[4], "color 5");
            Check.Equal(new Rgb(255, 128, 0), state.Keys[1], "key");
            Check.Equal(EffectId.Paint, ProfileFormat.Parse("{\"effect\":128,\"speed\":0,\"effectColors\":[]}").Effect, "paint");
            Check.Equal(EffectId.Solid, ProfileFormat.Parse("{\"effect\":4,\"effectColors\":{}}").Effect, "empty color object");
        }

        public static void OddValuesFallBack()
        {
            LightingState state = ProfileFormat.Parse(
                "{\"effect\":\"nope\",\"brightness\":99,\"effects\":{\"wave\":{\"speed\":\"fast\",\"direction\":\"sideways\"}," +
                "\"stacking\":{\"direction\":\"up\",\"colors\":[1,null,\"#zz\"]}},\"keys\":[\"red\",5]}");
            Check.Equal(EffectId.Wave, state.Effect, "effect");
            Check.Equal(5, state.Brightness, "brightness");
            Check.Equal(3, state.Active.Speed, "speed");
            Check.Equal(Direction.Right, state.Active.Direction, "direction");
            Check.Equal(Direction.Left, state.SettingsOf(EffectId.Stacking).Direction, "stacking cannot go up");
            Check.True(ProfileFormat.Parse("{\"effect\":7}").SameAs(new LightingState()), "unknown number");
        }

        public static void RejectsOtherFiles()
        {
            foreach (string text in new[] { "", "hello", "[]", "{}", "{\"effect\":", "null", "5" })
                Check.Throws<FormatException>(() => ProfileFormat.Parse(text));
        }

        public static void StoreSavesListsAndLoads()
        {
            using (var folder = new TemporaryFolder())
            {
                var store = new ProfileStore(Path.Combine(folder.Path, "data"));
                Check.Equal(0, store.List().Count, "empty store");
                Check.True(store.LoadSession() == null, "no session");
                var state = new LightingState { Effect = EffectId.Solid };
                store.Save("b", state);
                store.Save("A", state);
                store.Save("b", new LightingState { Effect = EffectId.Cycle });
                Check.True(store.List().SequenceEqual(new[] { "A", "b" }), "sorted names");
                Check.Equal(EffectId.Cycle, store.Load("b").Effect, "overwritten profile");
                store.SaveSession(state);
                store.SaveSession(state);
                Check.True(state.SameAs(store.LoadSession()), "session");
                Check.Equal(0, Directory.GetFiles(folder.Path, "*.tmp", SearchOption.AllDirectories).Length, "leftover files");
            }
        }

        public static void AutomaticUpdatesAreRemembered()
        {
            using (var folder = new TemporaryFolder())
            {
                var store = new ProfileStore(folder.Path);
                Check.True(store.LoadAutomaticUpdates(), "on at first");
                store.SaveAutomaticUpdates(false);
                Check.True(!new ProfileStore(folder.Path).LoadAutomaticUpdates(), "off");
                store.SaveAutomaticUpdates(true);
                Check.True(store.LoadAutomaticUpdates(), "on again");
                foreach (string text in new[] { "", "{ broken", "[]", "{\"automaticUpdates\":5}" })
                {
                    File.WriteAllText(Path.Combine(folder.Path, "settings.json"), text);
                    Check.True(store.LoadAutomaticUpdates(), "on with a broken file");
                }
                Check.Equal(0, store.List().Count, "settings are not a profile");
            }
        }

        public static void ABrokenSessionIsIgnored()
        {
            using (var folder = new TemporaryFolder())
            {
                File.WriteAllText(Path.Combine(folder.Path, "last.json"), "{ broken");
                Check.True(new ProfileStore(folder.Path).LoadSession() == null, "no session");
            }
        }

        public static void ImportCopiesAndKeepsTheOldFiles()
        {
            using (var folder = new TemporaryFolder())
            {
                string old = Path.Combine(folder.Path, "old");
                Directory.CreateDirectory(Path.Combine(old, "profiles"));
                File.WriteAllText(Path.Combine(old, "profiles", "Mine.json"), "{\"effect\":3}");
                File.WriteAllText(Path.Combine(old, "last.json"), "{\"effect\":1}");
                var store = new ProfileStore(Path.Combine(folder.Path, "new"));
                store.ImportFrom(old);
                Check.Equal(EffectId.Cycle, store.Load("Mine").Effect, "profile");
                Check.Equal(EffectId.Breathing, store.LoadSession().Effect, "session");
                Check.True(File.Exists(Path.Combine(old, "profiles", "Mine.json")), "old profile is still there");
                store.ImportFrom(Path.Combine(folder.Path, "missing"));
            }
        }

        public static void NamesAreChecked()
        {
            foreach (string good in new[] { "Mine", "My profile 2", "\u00C9t\u00E9", "a.b" })
                Check.True(ProfileStore.CheckName(good) == null, good + " is fine");
            foreach (string bad in new[] { "", "  ", "a/b", "a\\b", "a:b", "what?", "dot.", "con", "NUL.x", "..", new string('x', 61) })
                Check.True(ProfileStore.CheckName(bad) != null, bad + " is refused");
        }
    }
}
