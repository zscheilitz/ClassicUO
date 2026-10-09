// SPDX-License-Identifier: BSD-2-Clause

using ClassicUO.IO;
using ClassicUO.Utility;
using ClassicUO.Utility.Logging;
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace ClassicUO.Assets
{
    public sealed class SoundsLoader : UOFileLoader
    {
        private static readonly char[] _configFileDelimiters = { ' ', ',', '\t' };
        private static readonly Dictionary<int, (string, bool)> _musicData = new Dictionary<int, (string, bool)>();

        /// <summary>
        /// Sounds of the shard's own, as loose files, looked at before the archive.
        ///
        /// There is no patch file for sounds the way there is for maps, and Sound.def cannot help:
        /// it remaps an id to another id and skips any id that already holds data, so it can add
        /// an alias and can never replace a sound. Rewriting soundLegacyMUL.uop would work and
        /// means shipping a two hundred megabyte archive to change one clang.
        ///
        /// A folder does the same job for the price of a directory listing. Anything in
        /// Sounds/&lt;id&gt;.wav wins over the archive, and any id the archive does not have becomes
        /// a sound the shard can ask for - the client already allows ids up to 0xFFFF and the
        /// archive stops at 1666, so there are sixty-three thousand free.
        /// </summary>
        private readonly Dictionary<int, string> _ours = new Dictionary<int, string>();

        /// <summary>
        /// Music of the shard's own: where the tracks live, and which track each id plays, out of
        /// one plain text file named on the command line.
        ///
        /// The client's own answer is Music/Digital/Config.txt, which has to sit inside somebody
        /// else's install, next to somebody else's tracks, and is overwritten by a client patch.
        /// It is also one file per installation rather than one per shard, so two shards wanting
        /// two soundtracks cannot both have one.
        ///
        /// A file of ours, named with -music_config, is per shard by construction and can live
        /// wherever the rest of the shard's art does. It carries the folder as well as the
        /// tracks, so a soundtrack is a directory somebody drops in rather than fifty files
        /// copied over the originals.
        ///
        /// Read after Config.txt and applied over it - naming id 8 changes id 8 and leaves the
        /// other sixty-six alone.
        /// </summary>
        public string OurConfigPath { get; set; }

        /// <summary>Folders from the config's `dir` lines, in the order they were named.</summary>
        private readonly List<string> _ourMusicFolders = new List<string>();

        /// <summary>
        /// Our tracks by bare name, indexed once at load.
        ///
        /// Case-insensitive on purpose. The stock loader goes to the disk with a regex for every
        /// single track, because UO is not consistent about case and Linux is; one dictionary
        /// with an OrdinalIgnoreCase comparer settles that at load instead of per lookup.
        /// </summary>
        private readonly Dictionary<string, string> _ourMusic =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        /// <summary>Ids the config named, so one above the client's own cap still plays.</summary>
        private readonly HashSet<int> _ourMusicIds = new HashSet<int>();


        public const int MAX_SOUND_DATA_INDEX_COUNT = 0xFFFF;

        private UOFile _file;

        public SoundsLoader(UOFileManager fileManager) : base(fileManager)
        {
        }

        public override void Load()
        {
            string path = FileManager.GetUOFilePath("soundLegacyMUL.uop");

            if (FileManager.IsUOPInstallation && File.Exists(path))
            {
                _file = new UOFileUop(path, "build/soundlegacymul/{0:D8}.dat");
            }
            else
            {
                path = FileManager.GetUOFilePath("sound.mul");
                string idxpath = FileManager.GetUOFilePath("soundidx.mul");

                if (File.Exists(path) && File.Exists(idxpath))
                {
                    _file = new UOFileMul(path, idxpath);
                }
                else
                {
                    throw new FileNotFoundException("no sounds found");
                }
            }

            _file.FillEntries();

            LoadOurs();

            string def = FileManager.GetUOFilePath("Sound.def");

            if (File.Exists(def))
            {
                using (DefReader reader = new DefReader(def))
                {
                    while (reader.Next())
                    {
                        int index = reader.ReadInt();

                        if (index < 0 || index >= MAX_SOUND_DATA_INDEX_COUNT || index >= _file.Entries.Length || _file.Entries[index].Length > 0)
                        {
                            continue;
                        }

                        int[] group = reader.ReadGroup();

                        if (group == null)
                        {
                            continue;
                        }

                        for (int i = 0; i < group.Length; i++)
                        {
                            int checkIndex = group[i];

                            if (checkIndex < -1 || checkIndex >= MAX_SOUND_DATA_INDEX_COUNT)
                            {
                                continue;
                            }

                            ref UOFileIndex ind = ref _file.Entries[index];

                            if (checkIndex == -1)
                            {
                                ind = default;
                            }
                            else
                            {
                                ref readonly UOFileIndex outInd = ref _file.Entries[checkIndex];

                                if (outInd.Length == 0)
                                {
                                    continue;
                                }

                                _file.Entries[index] = _file.Entries[checkIndex];
                            }
                        }
                    }
                }
            }

            path = FileManager.GetUOFilePath(FileManager.Version >= ClientVersion.CV_4011C ?  @"Music/Digital/Config.txt" : @"Music/Config.txt");

            if (File.Exists(path))
            {
                using (var reader = new StreamReader(path))
                {
                    string line;

                    while ((line = reader.ReadLine()) != null)
                    {
                        if (TryParseConfigLine(line, out (int index, string name, bool loop) data))
                        {
                            _musicData[data.index] = (data.name, data.loop);
                        }
                    }
                }
            }
            else
            {
                _musicData.Add(0, ("oldult01", true));
                _musicData.Add(1, ("create1", false));
                _musicData.Add(2, ("dragflit", false));
                _musicData.Add(3, ("oldult02", true));
                _musicData.Add(4, ("oldult03", true));
                _musicData.Add(5, ("oldult04", true));
                _musicData.Add(6, ("oldult05", true));
                _musicData.Add(7, ("oldult06", true));
                _musicData.Add(8, ("stones2", true));
                _musicData.Add(9, ("britain1", true));
                _musicData.Add(10, ("britain2", true));
                _musicData.Add(11, ("bucsden", true));
                _musicData.Add(12, ("jhelom", false));
                _musicData.Add(13, ("lbcastle", false));
                _musicData.Add(14, ("linelle", false));
                _musicData.Add(15, ("magincia", true));
                _musicData.Add(16, ("minoc", true));
                _musicData.Add(17, ("ocllo", true));
                _musicData.Add(18, ("samlethe", false));
                _musicData.Add(19, ("serpents", true));
                _musicData.Add(20, ("skarabra", true));
                _musicData.Add(21, ("trinsic", true));
                _musicData.Add(22, ("vesper", true));
                _musicData.Add(23, ("wind", true));
                _musicData.Add(24, ("yew", true));
                _musicData.Add(25, ("cave01", false));
                _musicData.Add(26, ("dungeon9", false));
                _musicData.Add(27, ("forest_a", false));
                _musicData.Add(28, ("intown01", false));
                _musicData.Add(29, ("jungle_a", false));
                _musicData.Add(30, ("mountn_a", false));
                _musicData.Add(31, ("plains_a", false));
                _musicData.Add(32, ("sailing", false));
                _musicData.Add(33, ("swamp_a", false));
                _musicData.Add(34, ("tavern01", false));
                _musicData.Add(35, ("tavern02", false));
                _musicData.Add(36, ("tavern03", false));
                _musicData.Add(37, ("tavern04", false));
                _musicData.Add(38, ("combat1", false));
                _musicData.Add(39, ("combat2", false));
                _musicData.Add(40, ("combat3", false));
                _musicData.Add(41, ("approach", false));
                _musicData.Add(42, ("death", false));
                _musicData.Add(43, ("victory", false));
                _musicData.Add(44, ("btcastle", false));
                _musicData.Add(45, ("nujelm", true));
                _musicData.Add(46, ("dungeon2", false));
                _musicData.Add(47, ("cove", true));
                _musicData.Add(48, ("moonglow", true));
                _musicData.Add(49, ("zento", true));
                _musicData.Add(50, ("tokunodungeon", true));
                _musicData.Add(51, ("Taiko", true));
                _musicData.Add(52, ("dreadhornarea", true));
                _musicData.Add(53, ("elfcity", true));
                _musicData.Add(54, ("grizzledungeon", true));
                _musicData.Add(55, ("melisandeslair", true));
                _musicData.Add(56, ("paroxysmuslair", true));
                _musicData.Add(57, ("gwennoconversation", true));
                _musicData.Add(58, ("goodendgame", true));
                _musicData.Add(59, ("goodvsevil", true));
                _musicData.Add(60, ("greatearthserpents", true));
                _musicData.Add(61, ("humanoids_u9", true));
                _musicData.Add(62, ("minocnegative", true));
                _musicData.Add(63, ("paws", true));
                _musicData.Add(64, ("selimsbar", true));
                _musicData.Add(65, ("serpentislecombat_u7", true));
                _musicData.Add(66, ("valoriaships", true));
            }

            LoadOurMusic();
        }

        /// <summary>
        /// Index Sounds/&lt;id&gt;.wav, if the folder is there at all. One listing, at load.
        ///
        /// A File.Exists per sound played would be a disk hit every time somebody swings a sword.
        /// </summary>
        private void LoadOurs()
        {
            _ours.Clear();

            string folder = Path.Combine(FileManager.BasePath, "Sounds");

            if (!Directory.Exists(folder))
            {
                return;
            }

            foreach (string path in Directory.EnumerateFiles(folder, "*.wav"))
            {
                if (int.TryParse(Path.GetFileNameWithoutExtension(path), out int id)
                    && id >= 0 && id < MAX_SOUND_DATA_INDEX_COUNT)
                {
                    _ours[id] = path;
                }
            }

            if (_ours.Count > 0)
            {
                Log.Trace($"{_ours.Count} sound(s) of our own in {folder}");
            }
        }

        /// <summary>
        /// The samples out of a WAV, if it is one this can play.
        ///
        /// The stream these end up in is fixed at 22,050 Hz, mono, 16-bit - Sound.cs hard-codes
        /// all three - so anything else is refused rather than played. Handing it a 44,100 stereo
        /// file plays it at half speed an octave down, which sounds like a broken file rather
        /// than like a wrong header, and nobody would know where to look.
        /// </summary>
        private static byte[] ReadWave(string path)
        {
            byte[] raw;

            try
            {
                raw = File.ReadAllBytes(path);
            }
            catch (IOException e)
            {
                Log.Warn($"could not read {path}: {e.Message}");
                return null;
            }

            if (raw.Length < 44
                || raw[0] != 'R' || raw[1] != 'I' || raw[2] != 'F' || raw[3] != 'F'
                || raw[8] != 'W' || raw[9] != 'A' || raw[10] != 'V' || raw[11] != 'E')
            {
                Log.Warn($"{Path.GetFileName(path)} is not a WAV");
                return null;
            }

            // Walk the chunks rather than assuming the layout. A WAV written by anything but the
            // simplest encoder carries LIST and fact chunks before its data.
            int at = 12;
            int channels = 0, rate = 0, bits = 0;

            while (at + 8 <= raw.Length)
            {
                string kind = Encoding.ASCII.GetString(raw, at, 4);
                int size = BitConverter.ToInt32(raw, at + 4);

                if (size < 0 || at + 8 + size > raw.Length)
                {
                    size = raw.Length - at - 8;
                }

                if (kind == "fmt " && size >= 16)
                {
                    channels = BitConverter.ToInt16(raw, at + 10);
                    rate = BitConverter.ToInt32(raw, at + 12);
                    bits = BitConverter.ToInt16(raw, at + 22);
                }
                else if (kind == "data")
                {
                    if (channels != 1 || rate != 22050 || bits != 16)
                    {
                        Log.Warn(
                            $"{Path.GetFileName(path)} is {rate}Hz {channels}ch {bits}-bit; " +
                            "it has to be 22050 mono 16-bit, so it is being ignored");

                        return null;
                    }

                    byte[] body = new byte[size];
                    Buffer.BlockCopy(raw, at + 8, body, 0, size);

                    return body;
                }

                at += 8 + size + (size & 1);         // chunks are padded to an even length
            }

            Log.Warn($"{Path.GetFileName(path)} has no data chunk");

            return null;
        }

        public unsafe bool TryGetSound(int sound, out byte[] data, out string name)
        {
            data = null;
            name = null;

            if (sound < 0)
            {
                return false;
            }

            // Ours first, so a replacement replaces and a new id works at all.
            if (_ours.TryGetValue(sound, out string mine))
            {
                data = ReadWave(mine);

                if (data != null)
                {
                    name = Path.GetFileNameWithoutExtension(mine);

                    return true;
                }
            }

            ref var entry = ref _file.GetValidRefEntry(sound);
            if (entry.Length <= 0)
                return false;

            _file.Seek(entry.Offset, SeekOrigin.Begin);

            Span<byte> buf = stackalloc byte[40];
            _file.Read(buf);

            name = Encoding.UTF8.GetString(buf);
            data = new byte[entry.Length - 40];
            _file.Read(data);

            return true;
        }

        /// <summary>
        /// Read the shard's music config: `dir` lines saying where tracks live, and
        /// `&lt;id&gt; &lt;file&gt; [loop|once]` lines saying which track an id plays.
        ///
        /// Two passes, because a hand-edited file should not care whether its `dir` sits at the
        /// top or the bottom. Folders are collected and indexed first, then tracks are resolved
        /// against them.
        ///
        /// A track the config names that no folder holds warns at load, with the line number. The
        /// alternative is silence - UOMusic.BeforePlay swallows a missing file and plays nothing -
        /// so without this the symptom is a quiet client and no clue which line is wrong.
        /// </summary>
        internal void LoadOurMusic()
        {
            _ourMusicFolders.Clear();
            _ourMusic.Clear();
            _ourMusicIds.Clear();

            if (string.IsNullOrWhiteSpace(OurConfigPath))
            {
                return;
            }

            if (!File.Exists(OurConfigPath))
            {
                Log.Warn($"music config {OurConfigPath} is not there; music is the client's own");

                return;
            }

            string[] lines;

            try
            {
                lines = File.ReadAllLines(OurConfigPath);
            }
            catch (IOException e)
            {
                Log.Warn($"could not read {OurConfigPath}: {e.Message}");

                return;
            }

            string who = Path.GetFileName(OurConfigPath);

            // A relative folder is relative to the config itself, so the file and the tracks it
            // names can be moved as one thing.
            string home = Path.GetDirectoryName(Path.GetFullPath(OurConfigPath));

            if (string.IsNullOrEmpty(home))
            {
                home = FileManager.BasePath;
            }

            var tracks = new List<(int line, int index, string name, bool loop)>();

            for (int i = 0; i < lines.Length; i++)
            {
                List<string> words = Tokenize(lines[i]);

                if (words.Count == 0)
                {
                    continue;
                }

                if (string.Equals(words[0], "dir", StringComparison.OrdinalIgnoreCase))
                {
                    if (words.Count < 2)
                    {
                        Log.Warn($"{who}:{i + 1}: dir without a folder");

                        continue;
                    }

                    string folder = Path.IsPathRooted(words[1]) ? words[1] : Path.Combine(home, words[1]);

                    if (Directory.Exists(folder))
                    {
                        _ourMusicFolders.Add(folder);
                    }
                    else
                    {
                        Log.Warn($"{who}:{i + 1}: there is no folder {folder}");
                    }

                    continue;
                }

                if (!int.TryParse(words[0], out int index))
                {
                    Log.Warn($"{who}:{i + 1}: '{words[0]}' is neither dir nor a track id");

                    continue;
                }

                // The renderer caches music in an array of this same size, so this is the format's
                // bound rather than a taste.
                if (index < 0 || index >= MAX_SOUND_DATA_INDEX_COUNT)
                {
                    Log.Warn($"{who}:{i + 1}: track id {index} is out of range");

                    continue;
                }

                if (words.Count < 2)
                {
                    Log.Warn($"{who}:{i + 1}: id {index} with no track named");

                    continue;
                }

                bool loop = false;

                if (words.Count > 2)
                {
                    if (string.Equals(words[2], "loop", StringComparison.OrdinalIgnoreCase))
                    {
                        loop = true;
                    }
                    else if (!string.Equals(words[2], "once", StringComparison.OrdinalIgnoreCase))
                    {
                        Log.Warn($"{who}:{i + 1}: '{words[2]}' is not loop or once; treating it as once");
                    }
                }

                // Stored without its extension, the way Config.txt's names are, because that is
                // what both this index and the client's own path building expect.
                tracks.Add((i + 1, index, Path.GetFileNameWithoutExtension(words[1]), loop));
            }

            foreach (string folder in _ourMusicFolders)
            {
                IEnumerable<string> found;

                try
                {
                    found = Directory.EnumerateFiles(folder, "*.mp3", SearchOption.AllDirectories);
                }
                catch (IOException e)
                {
                    Log.Warn($"could not list {folder}: {e.Message}");

                    continue;
                }

                foreach (string path in found)
                {
                    string key = Path.GetFileNameWithoutExtension(path);

                    // The first folder named wins, so the order in the file is the search order.
                    if (!_ourMusic.ContainsKey(key))
                    {
                        _ourMusic[key] = path;
                    }
                }
            }

            foreach ((int line, int index, string name, bool loop) in tracks)
            {
                if (!_ourMusic.ContainsKey(name) && !HasStockTrack(name))
                {
                    Log.Warn(
                        $"{who}:{line}: no {name}.mp3 in any dir, nor in the client's own music " +
                        $"folder; id {index} will play nothing");
                }

                // Honoured whether or not the file turned up. Falling back to the track this id
                // used to play would quietly contradict the file somebody just edited.
                _musicData[index] = (name, loop);
                _ourMusicIds.Add(index);
            }

            if (tracks.Count > 0 || _ourMusicFolders.Count > 0)
            {
                Log.Trace(
                    $"{tracks.Count} track(s) of our own from {OurConfigPath}, " +
                    $"{_ourMusic.Count} file(s) across {_ourMusicFolders.Count} folder(s)");
            }
        }

        /// <summary>
        /// A config line as words: whitespace separated, double quotes around a name with a space
        /// in it, and a `#` starting a remark that runs to the end of the line.
        ///
        /// Not the stock parser. That one splits on spaces, commas and tabs, which leaves a track
        /// whose name holds a comma impossible to name, and it has no comments at all. This file
        /// is meant to be read and annotated by hand, so it gets both.
        /// </summary>
        private static List<string> Tokenize(string line)
        {
            var words = new List<string>();
            int at = 0;

            while (at < line.Length)
            {
                while (at < line.Length && char.IsWhiteSpace(line[at]))
                {
                    at++;
                }

                if (at >= line.Length || line[at] == '#')
                {
                    break;
                }

                if (line[at] == '"')
                {
                    int end = line.IndexOf('"', ++at);

                    if (end < 0)
                    {
                        end = line.Length;
                    }

                    words.Add(line.Substring(at, end - at));
                    at = end + 1;
                }
                else
                {
                    int start = at;

                    while (at < line.Length && !char.IsWhiteSpace(line[at]))
                    {
                        at++;
                    }

                    words.Add(line.Substring(start, at - start));
                }
            }

            return words;
        }

        /// <summary>
        /// Whether the client's own music folder holds a track by this name.
        ///
        /// Only used to decide whether a config line deserves a warning, so both folder layouts
        /// are tried rather than working out which one this installation uses.
        /// </summary>
        private bool HasStockTrack(string name)
        {
            return File.Exists(FileManager.GetUOFilePath($"Music/Digital/{name}.mp3"))
                || File.Exists(FileManager.GetUOFilePath($"Music/{name}.mp3"));
        }

        /// <summary>
        /// The file one of our tracks is in, if we have it.
        ///
        /// Asked before the client's own path is built, so a name our folders hold comes from
        /// there and every other name falls through to Music/Digital untouched.
        /// </summary>
        public bool TryGetOurMusicPath(string name, out string path)
        {
            return _ourMusic.TryGetValue(name, out path);
        }

        /// <summary>
        /// Whether the config named this id.
        ///
        /// The client drops any music id at or above 150 before it reaches here. That bound is
        /// the stock table's size, not the format's, so an id the shard defined for a track of its
        /// own is let through instead of being silently thrown away.
        /// </summary>
        public bool IsOurMusic(int index)
        {
            return _ourMusicIds.Contains(index);
        }

        /// <summary>
        ///     Attempts to parse a line from UO's music Config.txt.
        /// </summary>
        /// <param name="line">A line from the file.</param>
        /// <param name="?">If successful, contains a tuple with these fields: int songIndex, string songName, bool doesLoop</param>
        /// <returns>true if line could be parsed, false otherwise.</returns>
        private bool TryParseConfigLine(string line, out (int index, string name, bool loop) data)
        {
            data = default;

            string[] splits = line.Split(_configFileDelimiters);

            if (splits.Length < 2 || splits.Length > 3)
            {
                return false;
            }

            data.index = int.Parse(splits[0]);
            // check if name exists as file, ignoring case since UO isn't consistent with file case (necessary for *nix)
            // also, not every filename in Config.txt has a file extension, so let's strip it out just in case.
            data.name = GetTrueFileName(Path.GetFileNameWithoutExtension(splits[1]));
            data.loop = splits.Length == 3 && splits[2] == "loop";

            return true;
        }

        /// <summary>
        ///     Returns true filename from name, ignoring case since UO isn't consistent with file case (necessary for *nix)
        /// </summary>
        /// <param name="name">The filename from the music Config.txt</param>
        /// <returns>a string with the true case sensitive filename</returns>
        private string GetTrueFileName(string name)
        {
            // don't worry about subdirectories, we'll recursively search them all
            string dir = FileManager.BasePath + $"/Music";

            // Enumerate all files in the directory, using the file name as a pattern
            // This will list all case variants of the filename even on file systems that
            // are case sensitive.
            Regex  pattern = new Regex($"^{name}.mp3", RegexOptions.IgnoreCase);
            //string[] fileList = Directory.GetFiles(dir, "*.mp3", SearchOption.AllDirectories).Where(path => pattern.IsMatch(Path.GetFileName(path))).ToArray();
            string[] fileList = Directory.GetFiles(dir, "*.mp3", SearchOption.AllDirectories);
            fileList = Array.FindAll(fileList, path => pattern.IsMatch(Path.GetFileName(path)));

            if (fileList != null && fileList.Length != 0)
            {
                if (fileList.Length > 1)
                {
                    // More than one file with the same name but different case spelling found
                    Log.Warn($"Ambiguous File reference for {name}. More than one file found with different spellings.");
                }

                Log.Debug($"Loading music:\t\t{fileList[0]}");

                return Path.GetFileName(fileList[0]);
            }

            // If we've made it this far, there is no file with that name, regardless of case spelling
            // return name and GetMusic will fail gracefully (play nothing)
            Log.Warn($"No File found known as {name}");
            return name;
        }

        public bool TryGetMusicData(int index, out string name, out bool doesLoop)
        {
            name = null;
            doesLoop = false;

            if (_musicData.ContainsKey(index))
            {
                name = _musicData[index].Item1;

                doesLoop = _musicData[index].Item2;

                return true;
            }

            return false;
        }

        public override void ClearResources()
        {
            _musicData.Clear();
            _ourMusicFolders.Clear();
            _ourMusic.Clear();
            _ourMusicIds.Clear();
        }
    }
}
