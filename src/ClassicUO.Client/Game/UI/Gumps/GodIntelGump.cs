// SPDX-License-Identifier: BSD-2-Clause

using System;

using ClassicUO.Assets;
using ClassicUO.Game.GameObjects;
using ClassicUO.Game.Managers;
using ClassicUO.Game.Scenes;
using ClassicUO.Game.UI.Controls;
using ClassicUO.Renderer;
using ClassicUO.Utility;
using Microsoft.Xna.Framework;

namespace ClassicUO.Game.UI.Gumps
{
    /// <summary>
    /// An intelligence pane pinned to a mobile in staff god view.
    ///
    /// The text is composed entirely by the server and arrives as an ordinary
    /// property list (0xD6). That works because the shard is T2A, so
    /// ObjectPropertyList.Enabled is false server-side and ClientFeatures.
    /// TooltipsEnabled is false here -- nothing else emits or draws one, so the
    /// channel is free and cannot leak to a player. See UO-Blackrock entry 15.
    ///
    /// Which mobiles get a pane is therefore decided by the server with no extra
    /// protocol at all: a name-only property list is one line and means "no pane", a
    /// multi-line one means "pinned". Unpinning is the server pushing the header back
    /// on its own.
    ///
    /// Modelled on NameOverheadGump, with two deliberate differences: this clamps
    /// itself inside the camera instead of culling at the edge, because a pane on a
    /// mob near the screen edge still has to be readable; and it does not hang off the
    /// Ctrl+Shift object-handle system, which is capped at 200 and means something
    /// else.
    /// </summary>
    internal class GodIntelGump : Gump
    {
        private const int PaneWidth = 320;
        private const int Pad = 4;

        private AlphaBlendControl _background;
        private RenderedText _text;
        private string _shown;

        public GodIntelGump(World world, uint serial) : base(world, serial, 0)
        {
            CanMove = false;
            AcceptMouseInput = false;
            CanCloseWithRightClick = false;
            WantUpdateSize = false;

            _background = new AlphaBlendControl(0.7f) { Hue = 0x0481 };

            Add(_background);

            // Configured to match Tooltip, which is the one thing in the client that
            // demonstrably renders a multi-line property list. The differences that
            // matter are cell 5 rather than 30, recalculateWidthByInfo, and HTML mode
            // -- the font loader's HTML path is what turns the newlines between OPL
            // entries into actual lines.
            _text = RenderedText.Create
            (
                null,
                hue: 0x0035,
                font: 0xFF,
                isunicode: true,
                style: FontStyle.BlackBorder,
                cell: 5,
                align: TEXT_ALIGN_TYPE.TS_LEFT,
                maxWidth: PaneWidth - (Pad * 2),
                isHTML: true,
                recalculateWidthByInfo: true
            );

            Refresh();
        }

        /// <summary>
        /// Re-read the property list for this serial. Returns false when there is no
        /// longer a multi-line block, which is how the server says "unpinned".
        /// </summary>
        public bool Refresh()
        {
            if (!World.OPL.TryGetNameAndData(LocalSerial, out string name, out string data))
            {
                return false;
            }

            if (string.IsNullOrEmpty(data))
            {
                return false;
            }

            var body = string.IsNullOrEmpty(name) ? data : name + "\n" + data;

            if (body == _shown)
            {
                return true;
            }

            _shown = body;

            // These two are global state on the font loader, and RenderedText only
            // ever sets them, never clears them -- so whatever ran last wins unless
            // each renderer asserts its own. Tooltip re-asserts them on every draw for
            // the same reason. Set them around the one call that reads them.
            var fonts = Client.Game.UO.FileManager.Fonts;
            var wasRecalc = fonts.RecalculateWidthByInfo;

            fonts.SetUseHTML(true);
            fonts.RecalculateWidthByInfo = true;

            _text.MaxWidth = PaneWidth - (Pad * 2);
            _text.Text = body;

            fonts.RecalculateWidthByInfo = wasRecalc;
            fonts.SetUseHTML(false);

            Width = PaneWidth;
            Height = Math.Max(16, _text.Height) + (Pad * 2);

            _background.Width = Width;
            _background.Height = Height;

            return true;
        }

        public override void Update()
        {
            base.Update();

            if (IsDisposed)
            {
                return;
            }

            // The pane belongs to a god session. When the server drops the session the
            // view range comes back down, and this goes with it.
            if (!GodView.Active || World.Mobiles.Get(LocalSerial) == null || !Refresh())
            {
                Dispose();
            }
        }

        public override bool AddToRenderLists(RenderLists renderLists, int x, int y, ref float layerDepthRef)
        {
            if (IsDisposed)
            {
                return false;
            }

            Mobile m = World.Mobiles.Get(LocalSerial);

            if (m == null)
            {
                Dispose();

                return false;
            }

            Client.Game.UO.Animations.GetAnimationDimensions
            (
                m.AnimIndex,
                m.GetGraphicForAnimation(),
                0,
                0,
                m.IsMounted,
                0,
                out int centerX,
                out int centerY,
                out int width,
                out int height
            );

            x = (int)(m.RealScreenPosition.X + m.Offset.X + 22 + 5);
            y = (int)(m.RealScreenPosition.Y + (m.Offset.Y - m.Offset.Z) - (height + centerY + 8 + 10)
                      + (m.IsGargoyle && m.IsFlying ? -22 : !m.IsMounted ? 22 : 0));

            var camera = Client.Game.Scene.Camera;

            Point p = camera.WorldToScreen(new Point(x, y));

            x = p.X - (Width >> 1) + camera.Bounds.X;
            y = p.Y - Height + camera.Bounds.Y;

            // Clamp rather than cull. At 4x zoom the whole point is to watch something
            // far away, and a pane that vanishes at the edge of the viewport is worse
            // than one that slides along it.
            x = Math.Max(camera.Bounds.X, Math.Min(x, camera.Bounds.Right - Width));
            y = Math.Max(camera.Bounds.Y, Math.Min(y, camera.Bounds.Bottom - Height));

            X = x;
            Y = y;

            float layerDepth = layerDepthRef;
            Vector3 hueVector = ShaderHueTranslator.GetHueVector(0);
            var border = SolidColorTextureCache.GetTexture(Color.Black);

            renderLists.AddGumpNoAtlas
            (
                batcher =>
                {
                    batcher.DrawRectangle(border, x - 1, y - 1, Width + 1, Height + 1, hueVector, layerDepth);

                    return true;
                }
            );

            base.AddToRenderLists(renderLists, x, y, ref layerDepthRef);

            renderLists.AddGumpNoAtlas(batcher => _text.Draw(batcher, x + Pad, y + Pad, layerDepth));

            return true;
        }

        public override void Dispose()
        {
            _text?.Destroy();
            _text = null;

            base.Dispose();
        }

        /// <summary>
        /// Called from the 0xD6 handler. A multi-line block opens or refreshes a pane;
        /// a name-only one closes it.
        /// </summary>
        public static void OnPropertiesReceived(World world, uint serial)
        {
            if (world == null || !GodView.Active)
            {
                return;
            }

            var existing = UIManager.GetGump<GodIntelGump>(serial);

            if (!world.OPL.TryGetNameAndData(serial, out _, out string data) || string.IsNullOrEmpty(data))
            {
                existing?.Dispose();

                return;
            }

            if (existing != null)
            {
                existing.Refresh();

                return;
            }

            UIManager.Add(new GodIntelGump(world, serial));
        }
    }
}
