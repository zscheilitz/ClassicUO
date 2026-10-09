// SPDX-License-Identifier: BSD-2-Clause

using System;
using ClassicUO.Configuration;
using FluentAssertions;
using Xunit;

namespace ClassicUO.UnitTests.Configuration
{
    /// <summary>
    /// The launcher options that skip a login screen: which shard, which character, and
    /// when to ask anyway.
    ///
    /// Worth testing because every way of getting it wrong is silent and still lands the
    /// player somewhere -- the wrong shard, the wrong character, or the one that reads
    /// most like a client bug: an empty character slot, which is what "the only one there
    /// is" comes to if it is read as "the first one".
    ///
    /// The other half of what is tested here is restraint. Nothing is skipped that the
    /// launcher did not ask to skip, a name that matches nothing shows the list rather
    /// than picking a neighbour, and an account with no characters still reaches
    /// creation.
    /// </summary>
    public class FastLoginTests : IDisposable
    {
        private static readonly string[] OneShard = { "Blackrock" };
        private static readonly string[] TwoShards = { "Blackrock", "Blackrock Lab" };

        public FastLoginTests()
        {
            FastLogin.Reset();
        }

        public void Dispose()
        {
            // Static and shared, and per-launch by design; leave the next test the defaults.
            FastLogin.Reset();
        }

        [Fact]
        public void NothingPassedSkipsNothing()
        {
            FastLogin.PickShard(OneShard).Should().Be(-1);
            FastLogin.PickCharacter(new[] { "Zscheilitz", "", "" }).Should().Be(-1);
        }

        [Fact]
        public void TheOnlyShardIsTaken()
        {
            FastLogin.Enabled = true;

            FastLogin.PickShard(OneShard).Should().Be(0);
        }

        [Fact]
        public void AChoiceOfShardsIsLeftAlone()
        {
            FastLogin.Enabled = true;

            FastLogin.PickShard(TwoShards).Should().Be(-1);
        }

        [Fact]
        public void AShardNamedNeedsNoSwitchAndBeatsAChoice()
        {
            FastLogin.Shard = "  blackrock lab ";

            FastLogin.PickShard(TwoShards).Should().Be(1);
        }

        [Fact]
        public void AShardNotInTheListShowsTheList()
        {
            FastLogin.Shard = "Britannia";

            FastLogin.PickShard(TwoShards).Should().Be(-1);
        }

        [Fact]
        public void TheOnlyCharacterIsTakenWhereverItSits()
        {
            FastLogin.Enabled = true;

            FastLogin.PickCharacter(new[] { "", "", "Zscheilitz", "", "" }).Should().Be(2);
        }

        [Fact]
        public void AChoiceOfCharactersIsLeftAlone()
        {
            FastLogin.Enabled = true;

            FastLogin.PickCharacter(new[] { "Zscheilitz", "", "Kalthoff", "" }).Should().Be(-1);
        }

        [Fact]
        public void AnAccountWithNoCharactersStillReachesCreation()
        {
            FastLogin.Enabled = true;

            FastLogin.PickCharacter(new[] { "", "", "", "", "" }).Should().Be(-1);
        }

        [Fact]
        public void ACharacterNamedNeedsNoSwitchAndBeatsAChoice()
        {
            FastLogin.Character = "kalthoff";

            FastLogin.PickCharacter(new[] { "Zscheilitz", "", "Kalthoff", "" }).Should().Be(2);
        }

        [Fact]
        public void ACharacterNotOnTheAccountShowsTheList()
        {
            FastLogin.Character = "Kalthoff";

            FastLogin.PickCharacter(new[] { "Zscheilitz", "", "" }).Should().Be(-1);
        }

        /// <summary>The server pads the slots it sends; the launcher line will not.</summary>
        [Fact]
        public void APaddedNameStillMatches()
        {
            FastLogin.Character = "Zscheilitz";

            FastLogin.PickCharacter(new[] { "", "Zscheilitz  " }).Should().Be(1);
        }

        /// <summary>An unused slot is thirty bytes the server pads as it likes.</summary>
        [Fact]
        public void ASlotOfSpacesIsNotACharacter()
        {
            FastLogin.Enabled = true;

            FastLogin.PickCharacter(new[] { "              ", "Zscheilitz", "   " }).Should().Be(1);
        }

        [Fact]
        public void ANameOfSpacesMatchesNobody()
        {
            FastLogin.Character = "Kalthoff";

            FastLogin.PickCharacter(new[] { "     ", "   " }).Should().Be(-1);
        }

        [Fact]
        public void AnEmptyNameIsNoName()
        {
            FastLogin.Enabled = true;
            FastLogin.Shard = "   ";
            FastLogin.Character = string.Empty;

            FastLogin.PickShard(OneShard).Should().Be(0);
            FastLogin.PickCharacter(new[] { "", "Zscheilitz", "" }).Should().Be(1);
        }

        [Fact]
        public void DisarmingHandsBackEveryScreen()
        {
            FastLogin.Enabled = true;
            FastLogin.Shard = "Blackrock";
            FastLogin.Character = "Zscheilitz";

            FastLogin.Disarm();

            FastLogin.PickShard(OneShard).Should().Be(-1);
            FastLogin.PickCharacter(new[] { "Zscheilitz", "" }).Should().Be(-1);
        }

        [Fact]
        public void NoListAtAllIsNoAnswer()
        {
            FastLogin.Enabled = true;
            FastLogin.Character = "Zscheilitz";

            FastLogin.PickShard(null).Should().Be(-1);
            FastLogin.PickCharacter(null).Should().Be(-1);
        }

        [Fact]
        public void IsSetSaysWhetherTheLauncherAskedForAnything()
        {
            FastLogin.IsSet.Should().BeFalse();

            FastLogin.Shard = "Blackrock";

            FastLogin.IsSet.Should().BeTrue();
        }
    }
}
