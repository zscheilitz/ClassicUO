// SPDX-License-Identifier: BSD-2-Clause

using System;
using System.Collections.Generic;
using ClassicUO.Configuration;
using ClassicUO.Game.GameObjects;
using ClassicUO.Game.Scenes;
using ClassicUO.Game.UI.Gumps;
using ClassicUO.Input;
using ClassicUO.Resources;
using ClassicUO.Utility.Logging;

namespace ClassicUO.Game.Managers
{
    internal sealed class CommandManager
    {
        private readonly Dictionary<string, Action<string[]>> _commands = new Dictionary<string, Action<string[]>>();
        private readonly World _world;

        public CommandManager(World world)
        {
            _world = world;
        }

        public void Initialize()
        {
            Register
            (
                "info",
                s =>
                {
                    if (_world.TargetManager.IsTargeting)
                    {
                        _world.TargetManager.CancelTarget();
                    }

                    _world.TargetManager.SetTargeting(CursorTarget.SetTargetClientSide, CursorType.Target, TargetType.Neutral);
                }
            );

            // Raise or lower the god-view zoom ceiling without a rebuild. Only has
            // any effect while the server has this session in god view; the stock
            // 2.5x limit is untouched otherwise.
            Register
            (
                "godzoom",
                s =>
                {
                    if (ProfileManager.CurrentProfile == null)
                    {
                        return;
                    }

                    if (s.Length > 1 && float.TryParse(s[1], out float want))
                    {
                        ProfileManager.CurrentProfile.GodMaxZoom = Math.Max(2.5f, Math.Min(32f, want));

                        GodView.Reapply();
                    }

                    GameActions.Print(_world, string.Format(
                        "god zoom ceiling {0:0.##}x, now {1:0.##}x{2}",
                        ProfileManager.CurrentProfile.GodMaxZoom,
                        Client.Game.Scene?.Camera?.Zoom ?? 1f,
                        GodView.Active ? "" : " (god view is off)"));
                }
            );

            // Per-tile throttle while in god view. Keep it no faster than the
            // server's God.StepDelayMs or the server defers the surplus and the body
            // rubber-bands.
            Register
            (
                "godspeed",
                s =>
                {
                    if (ProfileManager.CurrentProfile == null)
                    {
                        return;
                    }

                    if (s.Length > 1 && int.TryParse(s[1], out int ms))
                    {
                        ProfileManager.CurrentProfile.GodStepDelay = Math.Max(20, Math.Min(400, ms));

                        GodView.Reapply();
                    }

                    GameActions.Print(_world, string.Format(
                        "god step delay {0}ms per tile running{1}",
                        ProfileManager.CurrentProfile.GodStepDelay,
                        GodView.Active ? "" : " (god view is off)"));
                }
            );

            // Whole-number upscale for the radar gump, for when a 130px minimap is
            // unreadable next to a large viewport.
            Register
            (
                "minimap",
                s =>
                {
                    if (ProfileManager.CurrentProfile == null)
                    {
                        return;
                    }

                    if (s.Length > 1 && int.TryParse(s[1], out int n))
                    {
                        ProfileManager.CurrentProfile.MiniMapScale = Math.Max(1, Math.Min(6, n));

                        UIManager.GetGump<MiniMapGump>()?.RequestUpdateContents();
                    }

                    GameActions.Print(_world, string.Format(
                        "minimap scale {0}x (reopen the radar if it does not resize)",
                        ProfileManager.CurrentProfile.MiniMapScale));
                }
            );

            // Where an intelligence pane went. Says which of the three links in the
            // chain is broken: god view off, the block never arrived, or it arrived
            // and the pane is not drawing.
            Register
            (
                "godintel",
                s =>
                {
                    var panes = 0;

                    foreach (var g in UIManager.Gumps)
                    {
                        if (g is GodIntelGump && !g.IsDisposed)
                        {
                            ++panes;
                        }
                    }

                    GameActions.Print(_world, string.Format(
                        "god view {0} (view range {1}) | {2} pane(s) open",
                        GodView.Active ? "ON" : "off", _world.ClientViewRange, panes));

                    var blocks = 0;

                    foreach (var mob in _world.Mobiles.Values)
                    {
                        if (_world.OPL.TryGetNameAndData(mob.Serial, out string n, out string d)
                            && !string.IsNullOrEmpty(d))
                        {
                            ++blocks;

                            if (blocks <= 3)
                            {
                                GameActions.Print(_world, string.Format(
                                    "  0x{0:X} {1} -- {2} line(s)",
                                    mob.Serial, n ?? "?", d.Split((char)10).Length + 1));
                            }
                        }
                    }

                    GameActions.Print(_world, string.Format(
                        "{0} mobile(s) hold a multi-line block; {1} held in world",
                        blocks, _world.Mobiles.Count));
                }
            );

            Register
            (
                "datetime",
                s =>
                {
                    if (_world.Player != null)
                    {
                        GameActions.Print(_world, string.Format(ResGeneral.CurrentDateTimeNowIs0, DateTime.Now));
                    }
                }
            );

            Register
            (
                "hue",
                s =>
                {
                    if (_world.TargetManager.IsTargeting)
                    {
                        _world.TargetManager.CancelTarget();
                    }

                    _world.TargetManager.SetTargeting(CursorTarget.HueCommandTarget, CursorType.Target, TargetType.Neutral);
                }
            );


            Register
            (
                "debug",
                s =>
                {
                    CUOEnviroment.Debug = !CUOEnviroment.Debug;

                }
            );
        }


        public void Register(string name, Action<string[]> callback)
        {
            name = name.ToLower();

            if (!_commands.ContainsKey(name))
            {
                _commands.Add(name, callback);
            }
            else
            {
                Log.Error($"Attempted to register command: '{name}' twice.");
            }
        }

        public void UnRegister(string name)
        {
            name = name.ToLower();

            if (_commands.ContainsKey(name))
            {
                _commands.Remove(name);
            }
        }

        public void UnRegisterAll()
        {
            _commands.Clear();
        }

        public void Execute(string name, params string[] args)
        {
            name = name.ToLower();

            if (_commands.TryGetValue(name, out Action<string[]> action))
            {
                action.Invoke(args);
            }
            else
            {
                Log.Warn($"Command: '{name}' not exists");
            }
        }

        public void OnHueTarget(Entity entity)
        {
            if (entity != null)
            {
                _world.TargetManager.Target(entity);
                Mouse.LastLeftButtonClickTime = 0;
                GameActions.Print(_world, string.Format(ResGeneral.ItemID0Hue1, entity.Graphic, entity.Hue));
            }
            else
            {
                Mouse.LastLeftButtonClickTime = 0;
            }
        }
    }
}