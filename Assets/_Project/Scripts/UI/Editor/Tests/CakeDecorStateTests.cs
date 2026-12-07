using System.Collections.Generic;
using CutiePie.Core.Data;
using NUnit.Framework;
using UnityEngine;

namespace CutiePie.UI.Editor.Tests
{
    /// <summary>
    /// G28-C: süs koyma / taşıma / silme kuralları, geri al, temizle, en fazla süs sınırı ve fırın puanına giden süs
    /// (CakeDecorState, CakeDecorHistory). Edit Mode testleridir (Window › General › Test Runner › EditMode); sahne,
    /// prefab ve kayıt kullanmazlar. Assembly-CSharp-Editor'dadır (projede ayrı test asmdef'i yok).
    /// </summary>
    public class CakeDecorStateTests
    {
        // Üst yüzeyin pasta tuvali pikseli cinsinden boyu (varsayılan DecorateArtSettings'e yakın) ve kenar payı.
        private static readonly Vector2 SurfaceSize = new Vector2(1186f, 256f);
        private const float Snap = 60f;
        private const int Max = 15;
        private const float Epsilon = 0.0001f;

        private const string Heart = "deco_heart";
        private const string Cherry = "deco_cherry";
        private const string Candle = "deco_candle";
        private const string Sprinkles = "visual_sprinkles";

        private static readonly Vector2 Center = new Vector2(0.5f, 0.5f);
        private static readonly Vector2 Left = new Vector2(0.3f, 0.5f);

        // Elipsin sağ kenarının 30 px dışı (pay içinde) ve 100 px dışı (pay dışında); üst kenarın 30 px üstü.
        private static readonly Vector2 NearRight = new Vector2(0.5f + (593f + 30f) / 1186f, 0.5f);
        private static readonly Vector2 FarRight = new Vector2(0.5f + (593f + 100f) / 1186f, 0.5f);
        private static readonly Vector2 NearTop = new Vector2(0.5f, 0.5f + (128f + 30f) / 256f);

        private static readonly HashSet<string> Scored = new HashSet<string> { Heart, Cherry, Candle };

        private static bool IsScored(string id) => Scored.Contains(id);

        private static DecorDropResult AddNew(CakeDecorState state, string id, Vector2 point) =>
            state.DropDecoration(id, CakeDecorState.NewDecoration, point, SurfaceSize, Snap, Max);

        private static DecorDropResult Move(CakeDecorState state, int index, Vector2 point) =>
            state.DropDecoration(null, index, point, SurfaceSize, Snap, Max);

        private static void AssertPoint(Vector2 expected, Vector2 actual)
        {
            Assert.AreEqual(expected.x, actual.x, Epsilon, "x");
            Assert.AreEqual(expected.y, actual.y, Epsilon, "y");
        }

        // ------------------------------------------------------------------ Koyma

        [Test]
        public void Add_InsideTop_PlacesDecoration()
        {
            var state = new CakeDecorState();

            Assert.AreEqual(DecorDropResult.Added, AddNew(state, Heart, Center));
            Assert.AreEqual(1, state.decorations.Count);
            Assert.AreEqual(Heart, state.decorations[0].decorationId);
            AssertPoint(Center, state.decorations[0].position);
        }

        [Test]
        public void Add_SameDecorationTwice_PlacesBoth()
        {
            var state = new CakeDecorState();

            AddNew(state, Sprinkles, Center);
            AddNew(state, Sprinkles, Left);

            Assert.AreEqual(2, state.decorations.Count);
            Assert.AreEqual(Sprinkles, state.decorations[1].decorationId);
        }

        [Test]
        public void Add_OutsideTop_DoesNothing()
        {
            var state = new CakeDecorState();

            Assert.AreEqual(DecorDropResult.Outside, AddNew(state, Heart, FarRight));
            Assert.AreEqual(0, state.decorations.Count);
        }

        [Test]
        public void Add_NearEdge_SnapsToNearestEdgePoint()
        {
            var state = new CakeDecorState();

            Assert.AreEqual(DecorDropResult.Added, AddNew(state, Heart, NearRight));
            AssertPoint(new Vector2(1f, 0.5f), state.decorations[0].position);

            Assert.AreEqual(DecorDropResult.Added, AddNew(state, Cherry, NearTop));
            AssertPoint(new Vector2(0.5f, 1f), state.decorations[1].position);
        }

        [Test]
        public void TryResolveTopPoint_InsideOnEdgeAndOutside()
        {
            Assert.IsTrue(CakeDecorState.TryResolveTopPoint(Left, SurfaceSize, Snap, out Vector2 inside));
            AssertPoint(Left, inside);

            // Köşe: dikdörtgenin içinde ama elipsin dışında, kenara uzak.
            Assert.IsFalse(CakeDecorState.TryResolveTopPoint(new Vector2(0.98f, 0.98f), SurfaceSize, Snap, out _));

            // Pay yokken elipsin hemen dışı geçersiz.
            Assert.IsFalse(CakeDecorState.TryResolveTopPoint(NearRight, SurfaceSize, 0f, out _));
        }

        // ------------------------------------------------------------------ Taşıma ve silme

        [Test]
        public void Move_InsideTop_ChangesPositionAndKeepsOrder()
        {
            var state = new CakeDecorState();
            AddNew(state, Heart, Center);
            AddNew(state, Cherry, Center);

            Assert.AreEqual(DecorDropResult.Moved, Move(state, 0, Left));

            Assert.AreEqual(2, state.decorations.Count);
            Assert.AreEqual(Heart, state.decorations[0].decorationId);
            AssertPoint(Left, state.decorations[0].position);
            AssertPoint(Center, state.decorations[1].position);
        }

        [Test]
        public void Move_ToSamePlace_ChangesNothing()
        {
            var state = new CakeDecorState();
            AddNew(state, Heart, Center);

            Assert.AreEqual(DecorDropResult.None, Move(state, 0, Center));
        }

        [Test]
        public void Move_OutsideTop_RemovesDecoration()
        {
            var state = new CakeDecorState();
            AddNew(state, Heart, Center);
            AddNew(state, Cherry, Left);

            Assert.AreEqual(DecorDropResult.Removed, Move(state, 0, FarRight));

            Assert.AreEqual(1, state.decorations.Count);
            Assert.AreEqual(Cherry, state.decorations[0].decorationId);
        }

        [Test]
        public void Move_NearEdge_SnapsInsteadOfRemoving()
        {
            var state = new CakeDecorState();
            AddNew(state, Heart, Center);

            Assert.AreEqual(DecorDropResult.Moved, Move(state, 0, NearRight));
            Assert.AreEqual(1, state.decorations.Count);
            AssertPoint(new Vector2(1f, 0.5f), state.decorations[0].position);
        }

        [Test]
        public void Move_InvalidIndex_ChangesNothing()
        {
            var state = new CakeDecorState();
            AddNew(state, Heart, Center);

            Assert.AreEqual(DecorDropResult.None, Move(state, 5, Left));
            Assert.AreEqual(1, state.decorations.Count);
        }

        // ------------------------------------------------------------------ Sınır

        [Test]
        public void Add_WhenFull_ReturnsFullAndKeepsLimit()
        {
            var state = new CakeDecorState();
            for (int i = 0; i < Max; i++)
            {
                Assert.AreEqual(DecorDropResult.Added, AddNew(state, Sprinkles, Center));
            }

            Assert.IsTrue(state.IsFull(Max));
            Assert.AreEqual(DecorDropResult.Full, AddNew(state, Heart, Center));
            Assert.AreEqual(Max, state.decorations.Count);

            // Dolu pastada taşıma çalışır; biri silinince yeniden konabilir.
            Assert.AreEqual(DecorDropResult.Moved, Move(state, 0, Left));
            Assert.AreEqual(DecorDropResult.Removed, Move(state, 0, FarRight));
            Assert.AreEqual(DecorDropResult.Added, AddNew(state, Heart, Center));
        }

        // ------------------------------------------------------------------ Geri al ve temizle

        [Test]
        public void Undo_RevertsPlaceMoveAndRemoveOneStepEach()
        {
            var state = new CakeDecorState();
            var history = new CakeDecorHistory();

            CakeDecorState before = state.Clone();
            AddNew(state, Heart, Center);
            history.Record(before, state);

            before = state.Clone();
            Move(state, 0, Left);
            history.Record(before, state);

            before = state.Clone();
            Move(state, 0, FarRight);
            history.Record(before, state);

            Assert.AreEqual(3, history.Count);
            Assert.AreEqual(0, state.decorations.Count);

            // Silme geri alınınca süs taşındığı yerde döner.
            Assert.IsTrue(history.TryUndo(state));
            Assert.AreEqual(1, state.decorations.Count);
            AssertPoint(Left, state.decorations[0].position);

            // Taşıma geri alınınca ilk yerine döner.
            Assert.IsTrue(history.TryUndo(state));
            AssertPoint(Center, state.decorations[0].position);

            // Koyma geri alınınca pasta boşalır.
            Assert.IsTrue(history.TryUndo(state));
            Assert.AreEqual(0, state.decorations.Count);
            Assert.IsFalse(history.TryUndo(state));
        }

        [Test]
        public void Undo_DropThatChangedNothing_IsNotRecorded()
        {
            var state = new CakeDecorState();
            var history = new CakeDecorHistory();

            CakeDecorState before = state.Clone();
            AddNew(state, Heart, FarRight);
            history.Record(before, state);

            Assert.AreEqual(0, history.Count);
        }

        [Test]
        public void Clear_RemovesEverythingAndUndoRestores()
        {
            var state = new CakeDecorState { coverCreamId = "cream_white" };
            state.SetRose(0, "cream_white");
            AddNew(state, Heart, Center);
            AddNew(state, Sprinkles, Left);
            var history = new CakeDecorHistory();

            CakeDecorState before = state.Clone();
            state.Clear();
            history.Record(before, state);

            Assert.IsTrue(state.IsEmpty);
            Assert.IsTrue(history.TryUndo(state));
            Assert.AreEqual("cream_white", state.coverCreamId);
            Assert.AreEqual(1, state.RoseCount);
            Assert.AreEqual(2, state.decorations.Count);
            AssertPoint(Left, state.decorations[1].position);
        }

        // ------------------------------------------------------------------ Fırın puanına giden süs

        [Test]
        public void ScoredTopping_RecipeToppingOnCake_IsChosenEvenIfNotFirst()
        {
            var state = new CakeDecorState();
            AddNew(state, Sprinkles, Center);
            AddNew(state, Heart, Center);
            AddNew(state, Cherry, Left);
            AddNew(state, Candle, Left);

            Assert.AreEqual(Cherry, state.ScoredToppingId(IsScored, Cherry));
        }

        [Test]
        public void ScoredTopping_RecipeToppingMissing_IsFirstScored()
        {
            var state = new CakeDecorState();
            AddNew(state, Sprinkles, Center);
            AddNew(state, Candle, Center);
            AddNew(state, Heart, Left);

            Assert.AreEqual(Candle, state.ScoredToppingId(IsScored, Cherry));
            Assert.AreEqual(Candle, state.ScoredToppingId(IsScored, null));
        }

        [Test]
        public void ScoredTopping_OnlyVisualOrEmpty_IsNull()
        {
            var state = new CakeDecorState();
            Assert.IsNull(state.ScoredToppingId(IsScored, Cherry));

            AddNew(state, Sprinkles, Center);
            Assert.IsNull(state.ScoredToppingId(IsScored, Cherry));
        }

        [Test]
        public void ScoredTopping_FollowsRemoveAndUndo()
        {
            var state = new CakeDecorState();
            var history = new CakeDecorHistory();
            AddNew(state, Cherry, Center);
            AddNew(state, Heart, Left);

            CakeDecorState before = state.Clone();
            Move(state, 0, FarRight);
            history.Record(before, state);
            Assert.AreEqual(Heart, state.ScoredToppingId(IsScored, Cherry));

            history.TryUndo(state);
            Assert.AreEqual(Cherry, state.ScoredToppingId(IsScored, Cherry));
        }

        [Test]
        public void Clone_CopiesDecorationsDeeply()
        {
            var state = new CakeDecorState();
            AddNew(state, Heart, Center);
            CakeDecorState copy = state.Clone();

            Move(state, 0, Left);

            AssertPoint(Center, copy.decorations[0].position);
            Assert.IsInstanceOf<DecorationPlacement>(copy.decorations[0]);
        }
    }
}
