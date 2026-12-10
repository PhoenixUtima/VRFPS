using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using VRFPS.Core;
using VRFPS.Player;

namespace VRFPS.Tests.PlayMode
{
    /// <summary>Se pencher ne déplace pas le corps : seule la vue bouge, la capsule reste en place.</summary>
    public class LeanTests
    {
        GameObject _rig, _table;
        Transform _head;
        CharacterController _cc;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.captureDeltaTime = 1f / 72f; // images de casque : sinon le déplacement par image passe sous minMoveDistance
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "LeanGround";
            ground.transform.localScale = Vector3.one * 2f;
            _rig = new GameObject("LeanRig");
            _cc = _rig.AddComponent<CharacterController>();
            _cc.radius = 0.25f;
            _cc.height = 1.7f;
            _head = new GameObject("Head").transform;
            _head.SetParent(_rig.transform, false);
            _head.localPosition = new Vector3(0f, 1.7f, 0f);
            var inputs = _rig.AddComponent<PlayerInputs>();
            var loco = _rig.AddComponent<RigLocomotion>();
            loco.Inputs = inputs;
            loco.Head = _head;
            yield return null; yield return null;
        }

        [TearDown]
        public void TearDown()
        {
            Time.captureDeltaTime = 0f;
            Object.Destroy(_rig);
            if (_table) Object.Destroy(_table);
            Object.Destroy(GameObject.Find("LeanGround"));
        }

        [UnityTest]
        public IEnumerator LeanOverTable_RigNotPushedBack()
        {
            _table = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _table.transform.position = new Vector3(0f, 0.45f, 0.7f); // bord avant à z = 0,40
            _table.transform.localScale = new Vector3(1.2f, 0.9f, 0.6f);
            Physics.SyncTransforms();
            for (int i = 0; i < 20; i++) yield return null; // posé au sol
            var start = _rig.transform.position;
            for (int i = 1; i <= 10; i++)
            {
                _head.localPosition = new Vector3(0f, 1.6f, 0.03f * i); // penché jusqu'à 30 cm
                yield return null;
            }
            Assert.Less(Mathf.Abs(_rig.transform.position.z - start.z), 0.005f, "pas repoussé de la table");
        }

        [UnityTest]
        public IEnumerator WalkBeyondLeanRadius_BodyFollows()
        {
            for (int i = 1; i <= 12; i++)
            {
                _head.localPosition = new Vector3(0f, 1.7f, 0.05f * i);
                yield return null;
            }
            Assert.AreEqual(0.6f - BodyAnchor.LeanRadius, _cc.center.z, 0.01f);
        }

        [UnityTest]
        public IEnumerator WalkDirection_DoesNotReverse_WhenHeadGoesPast90()
        {
            var loco = _rig.GetComponent<RigLocomotion>();
            for (int p = 0; p <= 130; p += 5)
            {
                _head.localRotation = Quaternion.Euler(p, 0f, 0f);
                yield return null;
                Assert.Greater(loco.Forward.z, 0.99f, $"avancer = devant soi, tête baissée de {p}°");
            }
        }

        [UnityTest]
        public IEnumerator SmallLean_CapsuleStays()
        {
            _head.localPosition = new Vector3(0.1f, 1.7f, 0.2f);
            yield return null; yield return null;
            Assert.AreEqual(0f, _cc.center.x, 1e-3f);
            Assert.AreEqual(0f, _cc.center.z, 1e-3f);
        }
    }
}
