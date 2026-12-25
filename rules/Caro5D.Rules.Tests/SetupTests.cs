using System;
using NUnit.Framework;

namespace Caro5D.Rules.Tests
{
    /// <summary>What the items of a run change about a game before its first move: the hands, the boards, the timelines.</summary>
    public class SetupTests
    {
        [Test]
        public void AHand_HoldsUpToThreeCardsOfEachKind()
        {
            var hand = new PlayerSetup(6, 3, 3);
            Assert.That((hand.ExpandCards, hand.RotateCards), Is.EqualTo((3, 3)));
            Assert.Throws<ArgumentOutOfRangeException>(() => new PlayerSetup(6, 4, 3));
            Assert.Throws<ArgumentOutOfRangeException>(() => new PlayerSetup(6, 3, 4));
        }
    }
}
