using ClassicUO.Utility;
using System.Collections.Generic;
using System.IO;
using static ClassicUO.Assets.AnimationsLoader;

namespace ClassicUO.Game.Data
{
    internal static class ChairTable
    {
        public static Dictionary<ushort, SittingInfoData> Table = new Dictionary<ushort, SittingInfoData>();

        public static void Load()
        {
            string path = Path.Combine(CUOEnviroment.ExecutablePath, "Data", "Client");

            if (!Directory.Exists(path))
            {
                Directory.CreateDirectory(path);
            }

            string chair = Path.Combine(path, "chair.txt");

            if (!File.Exists(chair))
            {
                using (StreamWriter writer = new StreamWriter(chair))
                {
                    foreach (var item in _defaultTable)
                    {
                        writer.WriteLine($"{item.Graphic},{item.Direction1},{item.Direction2},{item.Direction3},{item.Direction4},{item.OffsetY},{item.MirrorOffsetY}");
                    }
                }
            }

            TextFileParser chairParse = new TextFileParser(File.ReadAllText(chair), new[] { ' ', '\t', ',' }, new[] { '#', ';' }, new[] { '"', '"' });

            while (!chairParse.IsEOF())
            {
                List<string> ss = chairParse.ReadTokens();

                if (ss != null && ss.Count >= 7)
                {
                    ushort.TryParse(ss[0], out ushort graphic);
                    sbyte.TryParse(ss[1], out sbyte d1);
                    sbyte.TryParse(ss[2], out sbyte d2);
                    sbyte.TryParse(ss[3], out sbyte d3);
                    sbyte.TryParse(ss[4], out sbyte d4);
                    sbyte.TryParse(ss[5], out sbyte offsetY);
                    sbyte.TryParse(ss[6], out sbyte mirrorOffsetY);

                    Table.Add(graphic, new SittingInfoData(graphic, d1, d2, d3, d4, offsetY, mirrorOffsetY, false));
                }
            }

            // Beds to sit in: merged after the file, which is written once and never again, so
            // an install from before these shows them too. The file still wins.
            foreach (SittingInfoData[] beds in new[] { _bedSeats, _bedFeet })
            {
                foreach (var item in beds)
                {
                    if (!Table.ContainsKey(item.Graphic))
                    {
                        Table.Add(item.Graphic, item);
                    }
                }
            }
        }

        /// <summary>
        /// The bed tiles a body can sit up in, facing the foot of the bed whichever way it
        /// stands: the head tile of a small bed, and the front head tile of a four-poster (the
        /// back one stands behind the headboard and posts, which would hide a sitter). A server
        /// stands a body on the tile at the bed's own z; the posted two-tile beds, the elven
        /// beds and the bedrolls are left out.
        /// </summary>
        private static readonly SittingInfoData[] _bedSeats =
        {
            // Small beds, running south: the head on the north edge.
            Bed(0x0A5B, 4, 6), Bed(0x0A5E, 4, 6), Bed(0x0A63, 4, 6), Bed(0x0A64, 4, 6), Bed(0x0A66, 4, 6),

            // Small beds, running east: the head on the west edge.
            Bed(0x0A5D, 2, 6), Bed(0x0A60, 2, 6), Bed(0x0A69, 2, 6), Bed(0x0A6A, 2, 6),

            // Four-posters, running south.
            Bed(0x0A81, 4, -6), Bed(0x0A82, 4, -6), Bed(0x0DB4, 4, -6),

            // Four-posters, running east.
            Bed(0x0A70, 2, -6), Bed(0x0A7A, 2, -6), Bed(0x0A7C, 2, -6), Bed(0x0A84, 2, -6), Bed(0x0A8E, 2, -6)
        };

        /// <summary>
        /// The foot end of a bed, sat on like a bench: over whichever side the body faces, and
        /// never towards the pillow or the other half of a wide bed, where a body turned that
        /// way sits over the end instead. The four directions are north, east, south, west.
        /// </summary>
        private static readonly SittingInfoData[] _bedFeet =
        {
            // Small beds, running south: the end is the south side.
            Foot(0x0A5A, 4, 2, 4, 6, 6), Foot(0x0A5C, 4, 2, 4, 6, 6), Foot(0x0A5F, 4, 2, 4, 6, 6), Foot(0x0A65, 4, 2, 4, 6, 6), Foot(0x0A68, 4, 2, 4, 6, 6),

            // Small beds, running east.
            Foot(0x0A61, 0, 2, 4, 2, 6), Foot(0x0A62, 0, 2, 4, 2, 6), Foot(0x0A6B, 0, 2, 4, 2, 6),

            // Four-posters, running south: the east half, then the west.
            Foot(0x0A7E, 4, 2, 4, 4, -6), Foot(0x0DB0, 4, 2, 4, 4, -6),
            Foot(0x0A7F, 4, 4, 4, 6, -6), Foot(0x0DB1, 4, 4, 4, 6, -6),

            // Four-posters, running east: the south half, then the north.
            Foot(0x0A71, 2, 2, 4, 2, -6), Foot(0x0A78, 2, 2, 4, 2, -6), Foot(0x0A86, 2, 2, 4, 2, -6), Foot(0x0A8C, 2, 2, 4, 2, -6),
            Foot(0x0A72, 0, 2, 2, 2, -6), Foot(0x0A79, 0, 2, 2, 2, -6), Foot(0x0A87, 0, 2, 2, 2, -6), Foot(0x0A8D, 0, 2, 2, 2, -6)
        };

        private static readonly HashSet<ushort> _bedHeads = Graphics(_bedSeats);
        private static readonly HashSet<ushort> _bedFootEnds = Graphics(_bedFeet);

        /// <summary>
        /// The head of a bed a body can sit up in. This list and no other, whatever chair.txt
        /// says: Pathfinder.BedStep steps onto these where the shard allows it, and the shard
        /// has the same list (BedSit in its Custom/Beds).
        /// </summary>
        public static bool IsBedHead(ushort graphic)
        {
            return _bedHeads.Contains(graphic);
        }

        /// <summary>The foot end of a bed a body can sit on; the shard's list is BedWalk's.</summary>
        public static bool IsBedFoot(ushort graphic)
        {
            return _bedFootEnds.Contains(graphic);
        }

        /// <summary>
        /// The half of a four-poster whose other half is the tile in front: that half's blanket
        /// is drawn after this one, and over the lap of a body sat here unless the body is
        /// brought forward (MobileView). Two small beds side by side are left alone: there the
        /// second bed's rail does stand in front of the legs.
        /// </summary>
        public static bool IsBedFootBehind(ushort graphic)
        {
            return graphic is 0x0A72 or 0x0A79 or 0x0A87 or 0x0A8D or 0x0A7F or 0x0DB1;
        }

        private static HashSet<ushort> Graphics(SittingInfoData[] seats)
        {
            HashSet<ushort> graphics = new HashSet<ushort>();

            foreach (SittingInfoData seat in seats)
            {
                graphics.Add(seat.Graphic);
            }

            return graphics;
        }

        private static SittingInfoData Foot(ushort graphic, sbyte north, sbyte east, sbyte south, sbyte west, sbyte offsetY)
        {
            return new SittingInfoData(graphic, north, east, south, west, offsetY, offsetY, false);
        }

        private static SittingInfoData Bed(ushort graphic, sbyte face, sbyte offsetY)
        {
            return new SittingInfoData(graphic, face, face, face, face, offsetY, offsetY, false);
        }

        private static readonly SittingInfoData[] _defaultTable =
        {
            new SittingInfoData
            (
                0x0459,
                0,
                -1,
                4,
                -1,
                2,
                2,
                false
            ),
            new SittingInfoData
            (
                0x045A,
                -1,
                2,
                -1,
                6,
                2,
                2,
                false
            ),
            new SittingInfoData
            (
                0x045B,
                0,
                -1,
                4,
                -1,
                2,
                2,
                false
            ),
            new SittingInfoData
            (
                0x045C,
                -1,
                2,
                -1,
                6,
                2,
                2,
                false
            ),
            new SittingInfoData
            (
                0x0A2A,
                0,
                2,
                4,
                6,
                -4,
                -4,
                false
            ),
            new SittingInfoData
            (
                0x0A2B,
                0,
                2,
                4,
                6,
                -8,
                -8,
                false
            ),
            new SittingInfoData
            (
                0x0B2C,
                -1,
                2,
                -1,
                6,
                2,
                2,
                false
            ),
            new SittingInfoData
            (
                0x0B2D,
                0,
                -1,
                4,
                -1,
                2,
                2,
                false
            ),
            new SittingInfoData
            (
                0x0B2E,
                4,
                4,
                4,
                4,
                0,
                0,
                false
            ),
            new SittingInfoData
            (
                0x0B2F,
                2,
                2,
                2,
                2,
                6,
                6,
                false
            ),
            new SittingInfoData
            (
                0x0B30,
                6,
                6,
                6,
                6,
                -8,
                8,
                true
            ),
            new SittingInfoData
            (
                0x0B31,
                0,
                0,
                0,
                0,
                0,
                4,
                true
            ),
            new SittingInfoData
            (
                0x0B32,
                4,
                4,
                4,
                4,
                0,
                0,
                false
            ),
            new SittingInfoData
            (
                0x0B33,
                2,
                2,
                2,
                2,
                0,
                0,
                false
            ),
            new SittingInfoData
            (
                0x0B4E,
                2,
                2,
                2,
                2,
                0,
                0,
                false
            ),
            new SittingInfoData
            (
                0x0B4F,
                4,
                4,
                4,
                4,
                0,
                0,
                false
            ),
            new SittingInfoData
            (
                0x0B50,
                0,
                0,
                0,
                0,
                0,
                0,
                true
            ),
            new SittingInfoData
            (
                0x0B51,
                6,
                6,
                6,
                6,
                0,
                0,
                true
            ),
            new SittingInfoData
            (
                0x0B52,
                2,
                2,
                2,
                2,
                0,
                0,
                false
            ),
            new SittingInfoData
            (
                0x0B53,
                4,
                4,
                4,
                4,
                0,
                0,
                false
            ),
            new SittingInfoData
            (
                0x0B54,
                0,
                0,
                0,
                0,
                0,
                0,
                true
            ),
            new SittingInfoData
            (
                0x0B55,
                6,
                6,
                6,
                6,
                0,
                0,
                true
            ),
            new SittingInfoData
            (
                0x0B56,
                2,
                2,
                2,
                2,
                4,
                4,
                false
            ),
            new SittingInfoData
            (
                0x0B57,
                4,
                4,
                4,
                4,
                4,
                4,
                false
            ),
            new SittingInfoData
            (
                0x0B58,
                6,
                6,
                6,
                6,
                0,
                8,
                true
            ),
            new SittingInfoData
            (
                0x0B59,
                0,
                0,
                0,
                0,
                0,
                8,
                true
            ),
            new SittingInfoData
            (
                0x0B5A,
                2,
                2,
                2,
                2,
                8,
                8,
                false
            ),
            new SittingInfoData
            (
                0x0B5B,
                4,
                4,
                4,
                4,
                8,
                8,
                false
            ),
            new SittingInfoData
            (
                0x0B5C,
                0,
                0,
                0,
                0,
                0,
                8,
                true
            ),
            new SittingInfoData
            (
                0x0B5D,
                6,
                6,
                6,
                6,
                0,
                8,
                true
            ),
            new SittingInfoData
            (
                0x0B5E,
                0,
                2,
                4,
                6,
                -8,
                -8,
                false
            ),
            new SittingInfoData
            (
                0x0B5F,
                -1,
                2,
                -1,
                6,
                3,
                14,
                false
            ),
            new SittingInfoData
            (
                0x0B60,
                -1,
                2,
                -1,
                6,
                3,
                14,
                false
            ),
            new SittingInfoData
            (
                0x0B61,
                -1,
                2,
                -1,
                6,
                3,
                14,
                false
            ),
            new SittingInfoData
            (
                0x0B62,
                -1,
                2,
                -1,
                6,
                3,
                10,
                false
            ),
            new SittingInfoData
            (
                0x0B63,
                -1,
                2,
                -1,
                6,
                3,
                10,
                false
            ),
            new SittingInfoData
            (
                0x0B64,
                -1,
                2,
                -1,
                6,
                3,
                10,
                false
            ),
            new SittingInfoData
            (
                0x0B65,
                0,
                -1,
                4,
                -1,
                3,
                10,
                false
            ),
            new SittingInfoData
            (
                0x0B66,
                0,
                -1,
                4,
                -1,
                3,
                10,
                false
            ),
            new SittingInfoData
            (
                0x0B67,
                0,
                -1,
                4,
                -1,
                3,
                10,
                false
            ),
            new SittingInfoData
            (
                0x0B68,
                0,
                -1,
                4,
                -1,
                3,
                10,
                false
            ),
            new SittingInfoData
            (
                0x0B69,
                0,
                -1,
                4,
                -1,
                3,
                10,
                false
            ),
            new SittingInfoData
            (
                0x0B6A,
                0,
                -1,
                4,
                -1,
                3,
                10,
                false
            ),
            new SittingInfoData
            (
                0x0B91,
                4,
                4,
                4,
                4,
                6,
                6,
                false
            ),
            new SittingInfoData
            (
                0x0B92,
                4,
                4,
                4,
                4,
                6,
                6,
                false
            ),
            new SittingInfoData
            (
                0x0B93,
                2,
                2,
                2,
                2,
                6,
                6,
                false
            ),
            new SittingInfoData
            (
                0x0B94,
                2,
                2,
                2,
                2,
                6,
                6,
                false
            ),
            new SittingInfoData
            (
                0x0CF3,
                -1,
                2,
                -1,
                6,
                2,
                8,
                false
            ),
            new SittingInfoData
            (
                0x0CF4,
                -1,
                2,
                -1,
                6,
                2,
                8,
                false
            ),
            new SittingInfoData
            (
                0x0CF6,
                0,
                -1,
                4,
                -1,
                2,
                8,
                false
            ),
            new SittingInfoData
            (
                0x0CF7,
                0,
                -1,
                4,
                -1,
                2,
                8,
                false
            ),
            new SittingInfoData
            (
                0x0E50,
                4,
                4,
                4,
                4,
                4,
                4,
                false
            ), // SOUTH ONLY
            new SittingInfoData
            (
                0x0E51,
                4,
                4,
                4,
                4,
                4,
                4,
                false
            ), // SOUTH ONLY
            new SittingInfoData
            (
                0x0E52,
                2,
                2,
                2,
                2,
                0,
                0,
                false
            ), // EAST ONLY
            new SittingInfoData
            (
                0x0E53,
                2,
                2,
                2,
                2,
                0,
                0,
                false
            ), // EAST ONLY
            new SittingInfoData
            (
                0x1049,
                -1,
                2,
                -1,
                6,
                2,
                2,
                false
            ), // EAST/WEST
            new SittingInfoData
            (
                0x104A,
                0,
                -1,
                4,
                -1,
                2,
                2,
                false
            ), // NORTH/SOUTH
            new SittingInfoData
            (
                0x11FC,
                0,
                2,
                4,
                6,
                2,
                7,
                false
            ), // ANY
            new SittingInfoData
            (
                0x1207,
                0,
                -1,
                4,
                -1,
                3,
                10,
                false
            ), // NORTH/SOUTH
            new SittingInfoData
            (
                0x1208,
                0,
                -1,
                4,
                -1,
                3,
                10,
                false
            ), // NORTH/SOUTH
            new SittingInfoData
            (
                0x1209,
                0,
                -1,
                4,
                -1,
                3,
                10,
                false
            ), // NORTH/SOUTH
            new SittingInfoData
            (
                0x120A,
                0,
                -1,
                4,
                -1,
                3,
                10,
                false
            ), // NORTH/SOUTH
            new SittingInfoData
            (
                0x120B,
                0,
                -1,
                4,
                -1,
                3,
                10,
                false
            ), // NORTH/SOUTH
            new SittingInfoData
            (
                0x120C,
                0,
                -1,
                4,
                -1,
                3,
                10,
                false
            ), // NORTH/SOUTH
            new SittingInfoData
            (
                0x1218,
                4,
                4,
                4,
                4,
                4,
                4,
                false
            ), // SOUTH ONLY
            new SittingInfoData
            (
                0x1219,
                2,
                2,
                2,
                2,
                4,
                4,
                false
            ), // EAST ONLY
            new SittingInfoData
            (
                0x121A,
                0,
                0,
                0,
                0,
                0,
                8,
                true
            ), // NORTH ONLY
            new SittingInfoData
            (
                0x121B,
                6,
                6,
                6,
                6,
                0,
                8,
                true
            ), // WEST ONLY
            new SittingInfoData
            (
                0x1527,
                2,
                2,
                2,
                2,
                0,
                0,
                false
            ),
            new SittingInfoData
            (
                0x1771,
                0,
                2,
                4,
                6,
                0,
                0,
                false
            ),
            new SittingInfoData
            (
                0x1776,
                0,
                2,
                4,
                6,
                0,
                0,
                false
            ),
            new SittingInfoData
            (
                0x1779,
                0,
                2,
                4,
                6,
                0,
                0,
                false
            ),
            new SittingInfoData
            (
                0x1DC7,
                -1,
                2,
                -1,
                6,
                3,
                10,
                false
            ),
            new SittingInfoData
            (
                0x1DC8,
                -1,
                2,
                -1,
                6,
                3,
                10,
                false
            ),
            new SittingInfoData
            (
                0x1DC9,
                -1,
                2,
                -1,
                6,
                3,
                10,
                false
            ),
            new SittingInfoData
            (
                0x1DCA,
                0,
                -1,
                4,
                -1,
                3,
                10,
                false
            ),
            new SittingInfoData
            (
                0x1DCB,
                0,
                -1,
                4,
                -1,
                3,
                10,
                false
            ),
            new SittingInfoData
            (
                0x1DCC,
                0,
                -1,
                4,
                -1,
                3,
                10,
                false
            ),
            new SittingInfoData
            (
                0x1DCD,
                -1,
                2,
                -1,
                6,
                3,
                10,
                false
            ),
            new SittingInfoData
            (
                0x1DCE,
                -1,
                2,
                -1,
                6,
                3,
                10,
                false
            ),
            new SittingInfoData
            (
                0x1DCF,
                -1,
                2,
                -1,
                6,
                3,
                10,
                false
            ),
            new SittingInfoData
            (
                0x1DD0,
                0,
                -1,
                4,
                -1,
                3,
                10,
                false
            ),
            new SittingInfoData
            (
                0x1DD1,
                0,
                -1,
                4,
                -1,
                3,
                10,
                false
            ),
            new SittingInfoData
            (
                0x1DD2,
                -1,
                2,
                -1,
                6,
                3,
                10,
                false
            ),

            new SittingInfoData
            (
                0x2A58,
                4,
                4,
                4,
                4,
                0,
                0,
                false
            ),
            new SittingInfoData
            (
                0x2A59,
                2,
                2,
                2,
                2,
                0,
                0,
                false
            ),
            new SittingInfoData
            (
                0x2A5A,
                0,
                2,
                4,
                6,
                0,
                0,
                false
            ),
            new SittingInfoData
            (
                0x2A5B,
                0,
                2,
                4,
                6,
                10,
                10,
                false
            ),
            new SittingInfoData
            (
                0x2A7F,
                0,
                2,
                4,
                6,
                0,
                0,
                false
            ),
            new SittingInfoData
            (
                0x2A80,
                0,
                2,
                4,
                6,
                0,
                0,
                false
            ),
            new SittingInfoData
            (
                0x2DDF,
                0,
                2,
                4,
                6,
                2,
                2,
                false
            ),
            new SittingInfoData
            (
                0x2DE0,
                0,
                2,
                4,
                6,
                2,
                2,
                false
            ),
            new SittingInfoData
            (
                0x2DE3,
                2,
                2,
                2,
                2,
                4,
                4,
                false
            ),
            new SittingInfoData
            (
                0x2DE4,
                4,
                4,
                4,
                4,
                4,
                4,
                false
            ),
            new SittingInfoData
            (
                0x2DE5,
                6,
                6,
                6,
                6,
                4,
                4,
                false
            ),
            new SittingInfoData
            (
                0x2DE6,
                0,
                0,
                0,
                0,
                4,
                4,
                false
            ),
            new SittingInfoData
            (
                0x2DEB,
                0,
                0,
                0,
                0,
                4,
                4,
                false
            ),
            new SittingInfoData
            (
                0x2DEC,
                4,
                4,
                4,
                4,
                4,
                4,
                false
            ),
            new SittingInfoData
            (
                0x2DED,
                2,
                2,
                2,
                2,
                4,
                4,
                false
            ),
            new SittingInfoData
            (
                0x2DEE,
                6,
                6,
                6,
                6,
                4,
                4,
                false
            ),
            new SittingInfoData
            (
                0x2DF5,
                0,
                2,
                4,
                6,
                4,
                4,
                false
            ),
            new SittingInfoData
            (
                0x2DF6,
                0,
                2,
                4,
                6,
                4,
                4,
                false
            ),
            new SittingInfoData
            (
                0x3088,
                0,
                2,
                4,
                6,
                4,
                4,
                false
            ),
            new SittingInfoData
            (
                0x3089,
                0,
                2,
                4,
                6,
                4,
                4,
                false
            ),
            new SittingInfoData
            (
                0x308A,
                0,
                2,
                4,
                6,
                4,
                4,
                false
            ),
            new SittingInfoData
            (
                0x308B,
                0,
                2,
                4,
                6,
                4,
                4,
                false
            ),
            new SittingInfoData
            (
                0x319A,
                -1,
                2,
                -1,
                6,
                2,
                2,
                false
            ), // EAST/WEST
            new SittingInfoData
            (
                0x319B,
                0,
                -1,
                4,
                -1,
                2,
                2,
                false
            ), // NORTH/SOUTH
            new SittingInfoData
            (
                0x35ED,
                0,
                2,
                4,
                6,
                0,
                0,
                false
            ),
            new SittingInfoData
            (
                0x35EE,
                0,
                2,
                4,
                6,
                0,
                0,
                false
            ),

            new SittingInfoData
            (
                0x3DFF,
                0,
                -1,
                4,
                -1,
                2,
                2,
                false
            ),
            new SittingInfoData
            (
                0x3E00,
                -1,
                2,
                -1,
                6,
                2,
                2,
                false
            ),
            new SittingInfoData
            (
                0x4023,
                4,
                4,
                4,
                4,
                4,
                4,
                false
            ), // SOUTH ONLY
            new SittingInfoData
            (
                0x4024,
                2,
                2,
                2,
                2,
                0,
                0,
                false
            ), // EAST ONLY
            new SittingInfoData
            (
                0x4027,
                4,
                4,
                4,
                4,
                4,
                4,
                false
            ), // SOUTH ONLY
            new SittingInfoData
            (
                0x4028,
                4,
                4,
                4,
                4,
                4,
                4,
                false
            ), // SOUTH ONLY
            new SittingInfoData
            (
                0x4029,
                2,
                2,
                2,
                2,
                0,
                0,
                false
            ), // EAST ONLY
            new SittingInfoData
            (
                0x402A,
                2,
                2,
                2,
                2,
                0,
                0,
                false
            ), // EAST ONLY
            new SittingInfoData
            (
                0x4BDC,
                4,
                4,
                4,
                4,
                4,
                4,
                false
            ), // SOUTH ONLY
            new SittingInfoData
            (
                0x4C1B,
                4,
                4,
                4,
                4,
                4,
                4,
                false
            ), // SOUTH ONLY
            new SittingInfoData
            (
                0x4C1E,
                2,
                2,
                2,
                2,
                6,
                6,
                false
            ), // EAST ONLY
            new SittingInfoData
            (
                0x4C80,
                4,
                4,
                4,
                4,
                4,
                4,
                false
            ), // SOUTH ONLY
            new SittingInfoData
            (
                0x4C81,
                2,
                2,
                2,
                2,
                0,
                0,
                false
            ), // EAST ONLY
            new SittingInfoData
            (
                0x4C82,
                4,
                4,
                4,
                4,
                4,
                4,
                false
            ), // SOUTH ONLY
            new SittingInfoData
            (
                0x4C83,
                4,
                4,
                4,
                4,
                4,
                4,
                false
            ), // SOUTH ONLY
            new SittingInfoData
            (
                0x4C84,
                2,
                2,
                2,
                2,
                0,
                0,
                false
            ), // EAST ONLY
            new SittingInfoData
            (
                0x4C85,
                2,
                2,
                2,
                2,
                0,
                0,
                false
            ), // EAST ONLY
            new SittingInfoData
            (
                0x4C86,
                4,
                4,
                4,
                4,
                4,
                4,
                false
            ), // SOUTH ONLY
            new SittingInfoData
            (
                0x4C87,
                4,
                4,
                4,
                4,
                4,
                4,
                false
            ), // SOUTH ONLY
            new SittingInfoData
            (
                0x4C88,
                2,
                2,
                2,
                2,
                0,
                0,
                false
            ), // EAST ONLY
            new SittingInfoData
            (
                0x4C89,
                2,
                2,
                2,
                2,
                0,
                0,
                false
            ), // EAST ONLY
            new SittingInfoData
            (
                0x4C8A,
                2,
                2,
                2,
                2,
                0,
                0,
                false
            ), // EAST ONLY
            new SittingInfoData
            (
                0x4C8B,
                2,
                2,
                2,
                2,
                0,
                0,
                false
            ), // EAST ONLY
            new SittingInfoData
            (
                0x4C8C,
                2,
                2,
                2,
                2,
                0,
                0,
                false
            ), // EAST ONLY
            new SittingInfoData
            (
                0x4C8D,
                4,
                4,
                4,
                4,
                4,
                4,
                false
            ), // SOUTH ONLY
            new SittingInfoData
            (
                0x4C8E,
                4,
                4,
                4,
                4,
                4,
                4,
                false
            ), // SOUTH ONLY
            new SittingInfoData
            (
                0x4C8F,
                4,
                4,
                4,
                4,
                4,
                4,
                false
            ), // SOUTH ONLY
            new SittingInfoData
            (
                0x4DE0,
                2,
                2,
                2,
                2,
                0,
                0,
                false
            ), // EAST ONLY
            new SittingInfoData
            (
                0x63BC,
                0,
                -1,
                4,
                -1,
                3,
                10,
                false
            ),
            new SittingInfoData
            (
                0x63BD,
                0,
                -1,
                4,
                -1,
                3,
                10,
                false
            ),
            new SittingInfoData
            (
                0x63C3,
                -1,
                2,
                -1,
                6,
                3,
                14,
                false
            ),
            new SittingInfoData
            (
                0x63C4,
                -1,
                2,
                -1,
                6,
                3,
                14,
                false
            ),
            new SittingInfoData
            (
                0x996C,
                4,
                4,
                4,
                4,
                4,
                4,
                false
            ), // SOUTH ONLY
            new SittingInfoData
            (
                0x9977,
                2,
                2,
                2,
                2,
                0,
                0,
                false
            ), // EAST ONLY
            new SittingInfoData
            (
                0x9C57,
                6,
                6,
                6,
                6,
                6,
                4,
                false
            ), // WEST ONLY
            new SittingInfoData
            (
                0x9C58,
                6,
                6,
                6,
                6,
                6,
                4,
                false
            ), // WEST ONLY
            new SittingInfoData
            (
                0x9C59,
                0,
                0,
                0,
                0,
                4,
                4,
                false
            ), // NORTH ONLY
            new SittingInfoData
            (
                0x9C5A,
                0,
                0,
                0,
                0,
                4,
                4,
                false
            ), // NORTH ONLY
            new SittingInfoData
            (
                0x9C5D,
                6,
                6,
                6,
                6,
                6,
                4,
                false
            ), // WEST ONLY
            new SittingInfoData
            (
                0x9C5E,
                6,
                6,
                6,
                6,
                6,
                4,
                false
            ), // WEST ONLY
            new SittingInfoData
            (
                0x9C5F,
                6,
                6,
                6,
                6,
                6,
                4,
                false
            ), // WEST ONLY
            new SittingInfoData
            (
                0x9C60,
                0,
                0,
                0,
                0,
                4,
                4,
                false
            ), // NORTH ONLY
            new SittingInfoData
            (
                0x9C61,
                0,
                0,
                0,
                0,
                4,
                4,
                false
            ), // NORTH ONLY
            new SittingInfoData
            (
                0x9C62,
                0,
                0,
                0,
                0,
                4,
                4,
                false
            ), // NORTH ONLY
            new SittingInfoData
            (
                0x9E8E,
                0,
                0,
                0,
                0,
                4,
                4,
                false
            ), // NORTH ONLY
            new SittingInfoData
            (
                0x9E8F,
                6,
                6,
                6,
                6,
                6,
                4,
                false
            ), // WEST ONLY
            new SittingInfoData
            (
                0x9E90,
                2,
                2,
                2,
                2,
                0,
                0,
                false
            ), // EAST ONLY
            new SittingInfoData
            (
                0x9E91,
                4,
                4,
                4,
                4,
                4,
                4,
                false
            ), // SOUTH ONLY
            new SittingInfoData
            (
                0x9E9F,
                0,
                0,
                0,
                0,
                4,
                4,
                false
            ), // NORTH ONLY
            new SittingInfoData
            (
                0x9EA0,
                6,
                6,
                6,
                6,
                6,
                4,
                false
            ), // WEST ONLY
            new SittingInfoData
            (
                0x9EA1,
                4,
                4,
                4,
                4,
                4,
                4,
                false
            ), // SOUTH ONLY
            new SittingInfoData
            (
                0x9EA2,
                2,
                2,
                2,
                2,
                0,
                0,
                false
            ), // EAST ONLY
            new SittingInfoData
            (
                0xA05C,
                6,
                6,
                6,
                6,
                6,
                4,
                false
            ), // WEST ONLY
            new SittingInfoData
            (
                0xA05D,
                4,
                4,
                4,
                4,
                4,
                4,
                false
            ), // SOUTH ONLY
            new SittingInfoData
            (
                0xA05E,
                0,
                0,
                0,
                0,
                4,
                4,
                false
            ), // NORTH ONLY
            new SittingInfoData
            (
                0xA05F,
                2,
                2,
                2,
                2,
                0,
                0,
                false
            ), // EAST ONLY
            new SittingInfoData
            (
                0xA211,
                0,
                2,
                4,
                6,
                -4,
                -4,
                false
            ), // ANY
            new SittingInfoData
            (
                0xA4EA,
                4,
                4,
                4,
                4,
                4,
                4,
                false
            ), // SOUTH ONLY
            new SittingInfoData
            (
                0xA4EB,
                2,
                2,
                2,
                2,
                0,
                0,
                false
            ), // EAST ONLY
            new SittingInfoData
            (
                0xA586,
                4,
                4,
                4,
                4,
                4,
                4,
                false
            ), // SOUTH ONLY
            new SittingInfoData
            (
                0xA587,
                2,
                2,
                2,
                2,
                0,
                0,
                false
            ) // EAST ONLY
        };
    }
}
