using System.Collections.Generic;
using Ashveil.Core;
using NUnit.Framework;

namespace Ashveil.Tests
{
    public class CoreTests
    {
        struct A { public int V; }
        struct B { public int V; }

        [Test]
        public void EventBusDeliversInPublishOrderAfterFlush()
        {
            var bus = new EventBus();
            var log = new List<string>();
            bus.Subscribe((in A e) => log.Add("A" + e.V));
            bus.Subscribe((in B e) => log.Add("B" + e.V));

            bus.Publish(new A { V = 1 });
            bus.Publish(new B { V = 2 });
            bus.Publish(new A { V = 3 });
            Assert.IsEmpty(log, "rien n'est distribué avant Flush");

            bus.Flush();
            CollectionAssert.AreEqual(new[] { "A1", "B2", "A3" }, log);
        }

        sealed class Ticks : ITickable
        {
            public int Count;
            public void Tick(long tick) => Count++;
        }

        [Test]
        public void TickerRunsSixtyTicksPerSecondAndCapsCatchUp()
        {
            var ticker = new FixedTicker();
            var sim = new Ticks();
            for (int i = 0; i < 60; i++) ticker.Advance(1.0 / 60.0, sim);
            Assert.AreEqual(60, sim.Count, 1);

            sim.Count = 0;
            Assert.AreEqual(4, ticker.Advance(1.0, sim), "une image d'une seconde ne rattrape que 4 ticks");
        }

        sealed class Ctx { public int Entered; }

        sealed class Wait : IState<Ctx>
        {
            public IState<Ctx> Next;
            public int Frames;
            public void Enter(Ctx c) => c.Entered++;
            public IState<Ctx> Tick(Ctx c, int f) => f + 1 >= Frames ? Next : null;
            public void Exit(Ctx c) { }
        }

        [Test]
        public void StateMachineLeavesAfterItsFrames()
        {
            var ctx = new Ctx();
            var b = new Wait { Frames = 1000 };
            var a = new Wait { Frames = 3, Next = b };
            var sm = new StateMachine<Ctx>(ctx, a);
            sm.Tick(); sm.Tick();
            Assert.AreSame(a, sm.Current);
            sm.Tick();
            Assert.AreSame(b, sm.Current);
            Assert.AreEqual(0, sm.FramesInState);
            Assert.AreEqual(2, ctx.Entered);
        }
    }
}
