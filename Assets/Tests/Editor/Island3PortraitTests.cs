using LumiWorld.Acs;
using NUnit.Framework;
using UnityEngine;

namespace LumiWorld.Tests.Editor
{
    public class Island3PortraitTests
    {
        [TestCase("Sparkrunner")]
        [TestCase("Gildscarab")]
        [TestCase("Agavethorn")]
        [TestCase("Ambersting")]
        [TestCase("Mesamoth")]
        [TestCase("Pyrosable")]
        [TestCase("Sunquill")]
        [TestCase("Floradiloph")]
        [TestCase("Prismfin")]
        [TestCase("Vapormel")]
        [TestCase("Miraray")]
        [TestCase("Miragelynx")]
        [TestCase("Cinderlotl")]
        [TestCase("Ashplume")]
        [TestCase("Calderoise")]
        [TestCase("Pyrohawk")]
        public void HudLoadsIsland3FaceWithoutCreatureCard(string name)
        {
            var sprite = Resources.Load<Sprite>("UI/Production/Creatures/Portraits/" + name);
            Assert.That(sprite, Is.Not.Null);
            Assert.That(sprite.rect.size, Is.EqualTo(new Vector2(256, 256)));
            string id = "creature_" + name.ToLowerInvariant();
            Assert.That(HabitatCreaturePanelStyle.GetCreatureAvatar(id, CreatureQualityRank.RankI), Is.SameAs(sprite));
            Assert.That(HabitatCreaturePanelStyle.EmberDunePortrait(name + "_anm"), Is.SameAs(sprite));
            Assert.That(HabitatCreaturePanelStyle.ResolveCreatureData(id).displayName, Is.EqualTo(name));
        }
    }
}
