using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CutiePie.Core.Editor.Tests
{
    /// <summary>
    /// BackService (Android geri tuşu): en son kaydolan önce sorulur, false dönen alttakine geçer, kayıt/çıkış,
    /// tekrar kaydolanın en üste taşınması, işlem sırasında kayıt değişimi, yok edilmiş Unity nesneleri ve Enabled.
    /// </summary>
    public class BackServiceTests
    {
        private sealed class Handler : IBackHandler
        {
            private readonly string _name;
            private readonly List<string> _log;
            private readonly Func<bool> _result;

            public Handler(string name, List<string> log, bool consume = true) : this(name, log, () => consume)
            {
            }

            public Handler(string name, List<string> log, Func<bool> result)
            {
                _name = name;
                _log = log;
                _result = result;
            }

            public Action OnHandle;

            public bool HandleBack()
            {
                _log.Add(_name);
                OnHandle?.Invoke();
                return _result();
            }
        }

        private sealed class BehaviourHandler : MonoBehaviour, IBackHandler
        {
            public int Calls;

            public bool HandleBack()
            {
                Calls++;
                return true;
            }
        }

        private BackService _back;
        private List<string> _log;

        [SetUp]
        public void SetUp()
        {
            _back = new BackService();
            _log = new List<string>();
        }

        [Test]
        public void Empty_ReturnsFalse()
        {
            Assert.IsFalse(_back.Handle());
        }

        [Test]
        public void LastRegistered_IsAskedFirst_AndStopsWhenConsumed()
        {
            _back.Register(new Handler("scene", _log));
            _back.Register(new Handler("panel", _log));

            Assert.IsTrue(_back.Handle());
            CollectionAssert.AreEqual(new[] { "panel" }, _log);
        }

        [Test]
        public void NotConsumed_FallsThroughToNext()
        {
            _back.Register(new Handler("scene", _log));
            _back.Register(new Handler("panel", _log, false));

            Assert.IsTrue(_back.Handle());
            CollectionAssert.AreEqual(new[] { "panel", "scene" }, _log);
        }

        [Test]
        public void NoneConsumes_ReturnsFalse()
        {
            _back.Register(new Handler("a", _log, false));
            _back.Register(new Handler("b", _log, false));

            Assert.IsFalse(_back.Handle());
            CollectionAssert.AreEqual(new[] { "b", "a" }, _log);
        }

        [Test]
        public void Unregister_RemovesHandler()
        {
            var scene = new Handler("scene", _log);
            var panel = new Handler("panel", _log);
            _back.Register(scene);
            _back.Register(panel);
            _back.Unregister(panel);

            _back.Handle();
            CollectionAssert.AreEqual(new[] { "scene" }, _log);
            Assert.AreEqual(1, _back.Count);
        }

        [Test]
        public void RegisterAgain_MovesToTop_WithoutDuplicate()
        {
            var a = new Handler("a", _log);
            _back.Register(a);
            _back.Register(new Handler("b", _log));
            _back.Register(a);

            Assert.AreEqual(2, _back.Count);
            _back.Handle();
            CollectionAssert.AreEqual(new[] { "a" }, _log);
        }

        [Test]
        public void Null_IsIgnored()
        {
            _back.Register(null);
            _back.Unregister(null);
            Assert.AreEqual(0, _back.Count);
            Assert.IsFalse(_back.Handle());
        }

        // Ör. işleyici sahne değiştirir: kendi ve alttakinin kaydı kalkar; kalkan işleyiciye bu basışta sorulmaz.
        [Test]
        public void UnregisterDuringHandle_SkipsRemovedHandler()
        {
            var below = new Handler("below", _log);
            var top = new Handler("top", _log, false);
            top.OnHandle = () =>
            {
                _back.Unregister(top);
                _back.Unregister(below);
            };
            _back.Register(below);
            _back.Register(top);

            Assert.IsFalse(_back.Handle());
            CollectionAssert.AreEqual(new[] { "top" }, _log);
            Assert.AreEqual(0, _back.Count);
        }

        // İşlem sırasında yeni kaydolan bu basışta sorulmaz (bir sonrakinde en üsttedir).
        [Test]
        public void RegisterDuringHandle_AppliesFromNextPress()
        {
            var added = new Handler("added", _log);
            var top = new Handler("top", _log, false);
            top.OnHandle = () => _back.Register(added);
            _back.Register(new Handler("scene", _log));
            _back.Register(top);

            _back.Handle();
            CollectionAssert.AreEqual(new[] { "top", "scene" }, _log);

            _log.Clear();
            _back.Handle();
            CollectionAssert.AreEqual(new[] { "added" }, _log);
        }

        [Test]
        public void DestroyedBehaviour_IsSkipped()
        {
            var go = new GameObject("BackServiceTests");
            try
            {
                var behaviour = go.AddComponent<BehaviourHandler>();
                _back.Register(new Handler("scene", _log));
                _back.Register(behaviour);
                Object.DestroyImmediate(behaviour);

                Assert.IsTrue(_back.Handle());
                CollectionAssert.AreEqual(new[] { "scene" }, _log);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void Disabled_IgnoresPress()
        {
            _back.Register(new Handler("scene", _log));
            _back.Enabled = false;

            Assert.IsFalse(_back.Handle());
            Assert.IsEmpty(_log);

            _back.Enabled = true;
            Assert.IsTrue(_back.Handle());
        }
    }
}
