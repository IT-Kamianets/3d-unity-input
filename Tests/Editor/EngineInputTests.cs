using System.Collections.Generic;
using ITKamianets.Engine.Core;
using NUnit.Framework;
using UnityEngine.InputSystem;

namespace ITKamianets.Engine.Input.Editor.Tests
{
    public class EngineInputTests
    {
        sealed class MemoryStorage : IEngineStorage
        {
            readonly Dictionary<string, object> _values = new Dictionary<string, object>();
            public bool HasKey(string key) => _values.ContainsKey(key);
            public string GetString(string key, string fallback = null) => _values.TryGetValue(key, out var v) ? (string)v : fallback;
            public void SetString(string key, string value) => _values[key] = value;
            public float GetFloat(string key, float fallback = 0f) => _values.TryGetValue(key, out var v) ? (float)v : fallback;
            public void SetFloat(string key, float value) => _values[key] = value;
            public int GetInt(string key, int fallback = 0) => _values.TryGetValue(key, out var v) ? (int)v : fallback;
            public void SetInt(string key, int value) => _values[key] = value;
            public void Delete(string key) => _values.Remove(key);
            public void Save() { }
        }

        MemoryStorage _storage;

        [SetUp]
        public void SetUp()
        {
            _storage = new MemoryStorage();
            EngineServices.Set<IEngineStorage>(_storage);
        }

        [TearDown]
        public void TearDown()
        {
            EngineServices.Remove<IEngineStorage>();
        }

        static void DefineShop(InputActionMap map)
        {
            map.AddAction("Shop", InputActionType.Button).AddBinding("<Keyboard>/b", groups: EngineInputActions.Groups.KeyboardMouse);
        }

        [Test]
        public void A_game_map_added_later_gets_the_saved_keys()
        {
            // First run: the player rebinds Shop to N.
            using (var first = new EngineInput())
            {
                var shop = first.AddMap("Game", DefineShop).FindAction("Shop", true);
                shop.ApplyBindingOverride(0, "<Keyboard>/n");
                first.SaveBindings();
            }

            // Next run: the map is added after the saved keys were loaded.
            using (var second = new EngineInput())
            {
                var shop = second.AddMap("Game", DefineShop).FindAction("Shop", true);
                Assert.AreEqual("<Keyboard>/n", shop.bindings[0].effectivePath);
            }
        }

        [Test]
        public void Resetting_the_keys_keeps_the_dominant_hand()
        {
            using (var input = new EngineInput())
            {
                input.DominantHand = HandSide.Left;
                input.ResetBindingOverrides();

                var found = false;
                foreach (var binding in input.Player.Primary.bindings)
                {
                    if (binding.groups == null || !binding.groups.Contains(EngineInputActions.Groups.XR)) continue;
                    found = true;
                    Assert.AreEqual("<XRController>{LeftHand}/{TriggerButton}", binding.effectivePath);
                }
                Assert.IsTrue(found, "Primary has an XR binding");
            }
        }

        [TestCase(true, false, "Oculus Quest", InputScheme.XR)]
        [TestCase(true, true, "", InputScheme.XR)]
        [TestCase(true, false, "Pixel 8", InputScheme.Touch)]
        [TestCase(false, false, "", InputScheme.KeyboardMouse)]
        [TestCase(false, true, "PC", InputScheme.XR)]
        public void The_first_scheme_fits_the_device(bool mobile, bool xrActive, string model, InputScheme expected)
        {
            Assert.AreEqual(expected, EngineInput.InitialScheme(mobile, xrActive, model));
        }
    }
}
