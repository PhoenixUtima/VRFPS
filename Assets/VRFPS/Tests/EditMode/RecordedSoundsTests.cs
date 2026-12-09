using System.Linq;
using NUnit.Framework;
using VRFPS.Audio;
using VRFPS.Audio.Synth;

namespace VRFPS.Tests
{
    public class RecordedSoundsTests
    {
        const string D = RecordedSounds.Folder + "/";

        [Test]
        public void For_PicksOnlyThisSound_SortedByNumber()
        {
            var files = new[] { D + "ShotRifle_2.wav", D + "ShotRifle_10.wav", D + "ShotRifle_1.wav", D + "ShotRifleFar_1.wav", D + "CREDITS.md" };
            CollectionAssert.AreEqual(new[] { D + "ShotRifle_1.wav", D + "ShotRifle_2.wav", D + "ShotRifle_10.wav" },
                RecordedSounds.For(SoundId.ShotRifle, files).ToArray());
            CollectionAssert.AreEqual(new[] { D + "ShotRifleFar_1.wav" }, RecordedSounds.For(SoundId.ShotRifleFar, files).ToArray());
        }

        [Test]
        public void For_NoFile_Empty()
        {
            Assert.IsEmpty(RecordedSounds.For(SoundId.WindLoop, new[] { D + "ShotRifle_1.wav" }));
            Assert.IsEmpty(RecordedSounds.For(SoundId.WindLoop, new string[0]));
        }

        [Test]
        public void For_IgnoresMetaAndOtherExtensions()
        {
            var files = new[] { D + "MenuOpen_1.wav.meta", D + "MenuOpen_1.ogg", D + "MenuOpen_x.wav", D + "MenuOpen_1.wav", "Other\\MenuOpen_2.wav" };
            CollectionAssert.AreEqual(new[] { D + "MenuOpen_1.wav", "Other/MenuOpen_2.wav" },
                RecordedSounds.For(SoundId.MenuOpen, files).ToArray());
        }
    }
}
