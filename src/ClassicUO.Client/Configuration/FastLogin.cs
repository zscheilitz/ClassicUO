// SPDX-License-Identifier: BSD-2-Clause

using System;
using System.Collections.Generic;
using ClassicUO.Utility.Logging;

namespace ClassicUO.Configuration
{
    /// <summary>
    /// Launcher options for reaching the world without stopping at a list that decides
    /// nothing: <c>-fastlogin</c>, <c>-shard &lt;name&gt;</c> and
    /// <c>-character &lt;name&gt;</c>.
    ///
    /// The client already had one automatic path. <c>autologin</c> re-enters whatever
    /// was entered last, reading the shard out of <c>lastservernum</c> and
    /// <c>last_server_name</c> in settings.json and the character out of
    /// Data/Profiles/lastcharacter.json. This is the other half: a launcher states which
    /// shard and which character, or states nothing and takes the only one on offer.
    /// Neither answer is read from a file the last session happened to write, so a fresh
    /// install behaves like an old one and an account that has never logged in is as
    /// quick to enter as the one before it.
    ///
    /// Run-scoped, like <see cref="CUOEnviroment.SkipLoginScreen"/> and for the same
    /// reason: an argument on a command line is a statement about this launch. Keeping it
    /// in settings.json would go on skipping screens for launches that never asked, and
    /// <see cref="Settings.Save"/> runs during login, so it would be kept.
    ///
    /// A name that matches nothing shows the list. Naming the wrong shard must not
    /// quietly drop the player onto a different one, and naming a character that has
    /// since been deleted must not enter the world as whoever is left.
    /// </summary>
    internal static class FastLogin
    {
        /// <summary><c>-fastlogin</c>: take the only shard, and the only character, without asking.</summary>
        public static bool Enabled;

        /// <summary><c>-shard &lt;name&gt;</c>: the shard to enter, whatever else the list holds.</summary>
        public static string Shard;

        /// <summary><c>-character &lt;name&gt;</c>: the character to enter the world as.</summary>
        public static string Character;

        /// <summary>Whether the launcher asked for any of this.</summary>
        public static bool IsSet => Enabled || !string.IsNullOrWhiteSpace(Shard) || !string.IsNullOrWhiteSpace(Character);

        /// <summary>
        /// Whether the options still apply. Cleared the first time the player steps back or
        /// the server refuses a login, because either one means the launcher's assumption
        /// did not hold -- the named character is already in world, the password was wrong,
        /// the shard is not the one wanted after all -- and from there the screens are the
        /// player's again for the rest of the run.
        ///
        /// Without it, a shortcut naming a character the server will not let in is a client
        /// that cannot be talked out of it: every attempt picks the same name again, and the
        /// list it would otherwise be chosen from never appears.
        /// </summary>
        public static bool Armed { get; private set; } = true;

        public static void Disarm()
        {
            if (Armed && IsSet)
            {
                Log.Trace("FastLogin: disarmed; the shard and character lists are shown from here on.");
            }

            Armed = false;
        }

        /// <summary>The statics outlive any one login, so a test has to put them back.</summary>
        public static void Reset()
        {
            Enabled = false;
            Shard = null;
            Character = null;
            Armed = true;
        }

        /// <summary>
        /// Which shard to enter out of the names the login server sent, or -1 to show the
        /// server list.
        /// </summary>
        public static int PickShard(IReadOnlyList<string> names)
        {
            return Pick(names, Shard, "-shard", "server list");
        }

        /// <summary>
        /// Which character to enter the world as, out of the account's character slots, or
        /// -1 to show the character list. Empty slots are not characters, so an account with
        /// none at all goes to creation exactly as it always did.
        /// </summary>
        public static int PickCharacter(IReadOnlyList<string> names)
        {
            return Pick(names, Character, "-character", "account");
        }

        private static int Pick(IReadOnlyList<string> names, string wanted, string option, string where)
        {
            if (!Armed || names == null)
            {
                return -1;
            }

            if (!string.IsNullOrWhiteSpace(wanted))
            {
                wanted = wanted.Trim();

                for (int i = 0; i < names.Count; i++)
                {
                    string name = names[i];

                    if (!string.IsNullOrWhiteSpace(name) && name.Trim().Equals(wanted, StringComparison.InvariantCultureIgnoreCase))
                    {
                        return i;
                    }
                }

                Log.Warn($"FastLogin: {option} \"{wanted}\" is not in the {where}; showing the list.");

                return -1;
            }

            if (!Enabled)
            {
                return -1;
            }

            // "The only one there is" counts the filled entries and answers with that one.
            // The character list is fixed width and mostly empty, so the only character on an
            // account is not necessarily in the first slot, and the first slot of an account
            // whose first slot is empty is not a character at all.
            //
            // Blank rather than empty, because an unused slot is thirty bytes the server pads
            // as it likes. The client's own test for a filled slot is Length > 0, which counts
            // a row of spaces as a character; entering the world as one is the failure this
            // whole method exists to avoid.
            int only = -1;

            for (int i = 0; i < names.Count; i++)
            {
                if (string.IsNullOrWhiteSpace(names[i]))
                {
                    continue;
                }

                if (only >= 0)
                {
                    return -1;
                }

                only = i;
            }

            return only;
        }
    }
}
