using NUnit.Framework;
using VRFPS.Core;
using VRFPS.Weapons;

namespace VRFPS.Tests
{
    /// <summary>
    /// L'hôte n'accepte une arme au sol que si l'expéditeur la porte (ou vient de la porter), qu'aucun autre joueur ne la
    /// porte, et qu'elle n'est pas déjà au sol.
    /// </summary>
    public class DropRequestTests
    {
        static readonly ItemId R = WeaponInventory.StarterItem(1, WeaponId.Rifle);

        [Test]
        public void DropRequest_Carried_Accepted() =>
            Assert.IsTrue(PlayerLoadout.AcceptDropRequest(R, true, false, new ItemId[0]));

        [Test]
        public void DropRequest_OtherPlayersNumber_CarriedBySender_Accepted() =>
            Assert.IsTrue(PlayerLoadout.AcceptDropRequest(WeaponInventory.StarterItem(2, WeaponId.Rifle), true, false, new ItemId[0]));

        [Test]
        public void DropRequest_NotCarried_Refused() =>
            Assert.IsFalse(PlayerLoadout.AcceptDropRequest(R, false, false, new ItemId[0]));

        [Test]
        public void DropRequest_CarriedByAnother_Refused() =>
            Assert.IsFalse(PlayerLoadout.AcceptDropRequest(R, true, true, new ItemId[0]));

        [Test]
        public void DropRequest_None_Refused() =>
            Assert.IsFalse(PlayerLoadout.AcceptDropRequest(ItemId.None, true, false, new ItemId[0]));

        [Test]
        public void DropRequest_Duplicate_Refused() =>
            Assert.IsFalse(PlayerLoadout.AcceptDropRequest(R, true, false, new[] { R }));
    }
}
