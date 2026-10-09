using System;
using System.IO;
using ClassicUO.Assets;
using ClassicUO.Utility;
using FluentAssertions;
using Xunit;

namespace ClassicUO.UnitTests.Assets
{
    /// <summary>
    /// The shard's own music config: `dir` lines saying where tracks live and `&lt;id&gt; &lt;file&gt;
    /// [loop|once]` lines saying which track an id plays.
    ///
    /// Worth testing because it is a file people edit by hand and the failure is silence -
    /// UOMusic swallows a missing file and plays nothing - so a parser that quietly drops a
    /// line looks like a broken track rather than a broken line.
    /// </summary>
    public class MusicConfigTests : IDisposable
    {
        private readonly string _root;

        public MusicConfigTests()
        {
            _root = Path.Combine(Path.GetTempPath(), "cuo-music-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_root);
        }

        public void Dispose()
        {
            try
            {
                Directory.Delete(_root, true);
            }
            catch (IOException)
            {
                // a temp folder left behind is not worth failing a test over
            }
        }

        /// <summary>
        /// A loader with the config written out and read. Only the names of the mp3s matter -
        /// nothing reads their contents until something asks to play one - so they are empty.
        /// </summary>
        private SoundsLoader Load(string config, params string[] tracks)
        {
            foreach (string track in tracks)
            {
                string path = Path.Combine(_root, track);
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllBytes(path, Array.Empty<byte>());
            }

            string configPath = Path.Combine(_root, "Music.txt");
            File.WriteAllText(configPath, config);

            var loader = new SoundsLoader(new UOFileManager(ClientVersion.CV_70130, _root));

            // _musicData is static and shared, so start from nothing rather than from whatever
            // the previous test in this class left behind.
            loader.ClearResources();
            loader.OurConfigPath = configPath;
            loader.LoadOurMusic();

            return loader;
        }

        private static void ShouldBe(SoundsLoader loader, int id, string name, bool loop)
        {
            loader.TryGetMusicData(id, out string got, out bool gotLoop).Should().BeTrue();
            got.Should().Be(name);
            gotLoop.Should().Be(loop);
        }

        [Fact]
        public void A_Track_Line_Maps_The_Id_And_Finds_The_File()
        {
            var loader = Load("dir tracks\n23 wind loop\n", "tracks/wind.mp3");

            ShouldBe(loader, 23, "wind", true);

            loader.TryGetOurMusicPath("wind", out string path).Should().BeTrue();
            path.Should().Be(Path.Combine(_root, "tracks", "wind.mp3"));
        }

        [Fact]
        public void Only_The_Ids_Named_Are_Touched()
        {
            var loader = Load("dir tracks\n23 wind loop\n", "tracks/wind.mp3");

            // Nothing invented for an id the file never mentions. In a real client that id
            // keeps whatever Config.txt gave it; here the table starts empty.
            loader.TryGetMusicData(24, out _, out _).Should().BeFalse();
            loader.IsOurMusic(23).Should().BeTrue();
            loader.IsOurMusic(24).Should().BeFalse();
        }

        [Fact]
        public void Once_Is_The_Default_And_Loop_Is_Explicit()
        {
            var loader = Load(
                "dir tracks\n1 create\n2 death once\n3 wind loop\n",
                "tracks/create.mp3", "tracks/death.mp3", "tracks/wind.mp3");

            ShouldBe(loader, 1, "create", false);
            ShouldBe(loader, 2, "death", false);
            ShouldBe(loader, 3, "wind", true);
        }

        [Fact]
        public void Remarks_And_Blank_Lines_Are_Ignored()
        {
            var loader = Load(
                "# the whole line is a remark\n\n   \ndir tracks\n\n23 wind loop  # and so is this\n",
                "tracks/wind.mp3");

            ShouldBe(loader, 23, "wind", true);
            loader.TryGetOurMusicPath("wind", out _).Should().BeTrue();
        }

        [Fact]
        public void A_Quoted_Name_May_Hold_Spaces()
        {
            var loader = Load("dir tracks\n23 \"a long walk.mp3\" loop\n", "tracks/a long walk.mp3");

            ShouldBe(loader, 23, "a long walk", true);
            loader.TryGetOurMusicPath("a long walk", out string path).Should().BeTrue();
            path.Should().Be(Path.Combine(_root, "tracks", "a long walk.mp3"));
        }

        [Fact]
        public void A_Dir_At_The_Bottom_Still_Counts()
        {
            // Two passes exist for this: a hand-edited file should not care about the order of
            // its own lines.
            var loader = Load("23 wind loop\ndir tracks\n", "tracks/wind.mp3");

            ShouldBe(loader, 23, "wind", true);
            loader.TryGetOurMusicPath("wind", out _).Should().BeTrue();
        }

        [Fact]
        public void The_First_Dir_Named_Wins()
        {
            var loader = Load(
                "dir first\ndir second\n23 wind loop\n",
                "first/wind.mp3", "second/wind.mp3");

            loader.TryGetOurMusicPath("wind", out string path).Should().BeTrue();
            path.Should().Be(Path.Combine(_root, "first", "wind.mp3"));
        }

        [Fact]
        public void Subfolders_Are_Searched()
        {
            var loader = Load("dir tracks\n23 wind loop\n", "tracks/cities/north/wind.mp3");

            loader.TryGetOurMusicPath("wind", out string path).Should().BeTrue();
            path.Should().Be(Path.Combine(_root, "tracks", "cities", "north", "wind.mp3"));
        }

        [Fact]
        public void Names_Match_Whatever_The_Case()
        {
            // UO is not consistent about case and Linux is, which is why the stock loader goes
            // to the disk with a regex per track.
            var loader = Load("dir tracks\n23 WIND loop\n", "tracks/Wind.mp3");

            loader.TryGetOurMusicPath("WIND", out string path).Should().BeTrue();
            path.Should().Be(Path.Combine(_root, "tracks", "Wind.mp3"));
        }

        [Fact]
        public void An_Extension_In_The_Config_Is_Tolerated()
        {
            var loader = Load("dir tracks\n23 wind.mp3 loop\n", "tracks/wind.mp3");

            // Stored without it, the way Config.txt's names are.
            ShouldBe(loader, 23, "wind", true);
            loader.TryGetOurMusicPath("wind", out _).Should().BeTrue();
        }

        [Fact]
        public void A_Bad_Line_Is_Skipped_And_The_Rest_Still_Reads()
        {
            var loader = Load(
                "dir tracks\nnonsense here\n23 wind loop\n99999999 wind\n7\n24 cove loop\n",
                "tracks/wind.mp3", "tracks/cove.mp3");

            ShouldBe(loader, 23, "wind", true);
            ShouldBe(loader, 24, "cove", true);

            // Out of range, and an id with no track named.
            loader.TryGetMusicData(99999999, out _, out _).Should().BeFalse();
            loader.TryGetMusicData(7, out _, out _).Should().BeFalse();
        }

        [Fact]
        public void An_Id_Above_The_Stock_Cap_Is_Ours()
        {
            // The client drops any music id at or above 150 unless it is one of ours. That cap
            // is the stock table's size, not the format's.
            var loader = Load("dir tracks\n200 wind loop\n", "tracks/wind.mp3");

            ShouldBe(loader, 200, "wind", true);
            loader.IsOurMusic(200).Should().BeTrue();
        }

        [Fact]
        public void A_Named_Track_Is_Honoured_Even_When_The_File_Is_Missing()
        {
            // Falling back to the track the id used to play would quietly contradict the file
            // somebody just edited, so the mapping stands and the load warns instead.
            var loader = Load("dir tracks\n23 absent loop\n", "tracks/wind.mp3");

            ShouldBe(loader, 23, "absent", true);
            loader.TryGetOurMusicPath("absent", out _).Should().BeFalse();
        }

        [Fact]
        public void No_Config_Changes_Nothing()
        {
            var loader = new SoundsLoader(new UOFileManager(ClientVersion.CV_70130, _root));
            loader.ClearResources();

            loader.OurConfigPath = Path.Combine(_root, "not-there.txt");
            loader.LoadOurMusic();

            loader.TryGetMusicData(23, out _, out _).Should().BeFalse();
            loader.IsOurMusic(23).Should().BeFalse();

            loader.OurConfigPath = null;
            loader.LoadOurMusic();

            loader.TryGetMusicData(23, out _, out _).Should().BeFalse();
        }

        [Fact]
        public void A_Later_Line_Wins_Over_An_Earlier_One()
        {
            var loader = Load(
                "dir tracks\n23 wind loop\n23 cove once\n",
                "tracks/wind.mp3", "tracks/cove.mp3");

            ShouldBe(loader, 23, "cove", false);
        }
    }
}
