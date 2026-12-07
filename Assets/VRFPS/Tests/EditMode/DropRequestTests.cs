using NUnit.Framework;
using VRFPS.Core;
using VRFPS.Weapons;

namespace VRFPS.Tests
{
    /// <summary>L'hôte n'accepte une arme au sol que pour un numéro de l'expéditeur, pas déjà au sol.</summary>
    public class DropRequestTests
    {
        [Test]
        public void DropRequest_OwnItem_Accepted() =>
            Assert.IsTrue(PlayerLoadout.AcceptDropRequest(WeaponInventory.StarterItem(1, WeaponId.Rifle), 1, new ItemId[0]));

        [Test]
        public void DropRequest_ForeignItem_Refused() =>
            Assert.IsFalse(PlayerLoadout.AcceptDropRequest(WeaponInventory.StarterItem(2, WeaponId.Rifle), 1, new ItemId[0]));

        [Test]
        public void DropRequest_None_Refused() =>
            Assert.IsFalse(PlayerLoadout.AcceptDropRequest(ItemId.None, 0, new ItemId[0]));

        [Test]
        public void DropRequest_Duplicate_Refused()
        {
            var r = WeaponInventory.StarterItem(1, WeaponId.Rifle);
            Assert.IsFalse(PlayerLoadout.AcceptDropRequest(r, 1, new[] { r }));
        }
    }
}
