using System;
using System.Collections.Generic;

namespace Ashveil.Core
{
    /// <summary>Abonné à un type d'événement. Reçoit l'événement par référence en lecture seule.</summary>
    public delegate void EventHandler<T>(in T evt) where T : struct;

    /// <summary>
    /// Bus d'événements typés, sans allocation une fois préchauffé.
    /// La Logic publie pendant un tick ; les événements sont mis en file puis distribués
    /// par <see cref="Flush"/> une fois le tick terminé, dans l'ordre exact de publication.
    /// Un abonné voit donc toujours un état de simulation cohérent.
    /// </summary>
    public sealed class EventBus
    {
        interface IChannel
        {
            void DispatchNext();
            void Clear();
        }

        sealed class Channel<T> : IChannel where T : struct
        {
            readonly Queue<T> _pending = new Queue<T>(32);
            EventHandler<T>[] _handlers = Array.Empty<EventHandler<T>>();

            public void Add(EventHandler<T> h)
            {
                // Copie à l'abonnement (rare) pour que la distribution n'alloue jamais.
                var next = new EventHandler<T>[_handlers.Length + 1];
                Array.Copy(_handlers, next, _handlers.Length);
                next[_handlers.Length] = h;
                _handlers = next;
            }

            public void Remove(EventHandler<T> h)
            {
                int i = Array.IndexOf(_handlers, h);
                if (i < 0) return;
                var next = new EventHandler<T>[_handlers.Length - 1];
                Array.Copy(_handlers, 0, next, 0, i);
                Array.Copy(_handlers, i + 1, next, i, _handlers.Length - i - 1);
                _handlers = next;
            }

            public void Enqueue(in T evt) => _pending.Enqueue(evt);

            public void DispatchNext()
            {
                T evt = _pending.Dequeue();
                var handlers = _handlers; // instantané : un désabonnement pendant la distribution est sans risque
                for (int i = 0; i < handlers.Length; i++) handlers[i](in evt);
            }

            public void Clear() => _pending.Clear();
        }

        readonly Dictionary<Type, IChannel> _channels = new Dictionary<Type, IChannel>(64);
        // Ordre global de publication, tous types confondus.
        readonly Queue<IChannel> _order = new Queue<IChannel>(256);

        Channel<T> Get<T>() where T : struct
        {
            if (_channels.TryGetValue(typeof(T), out var c)) return (Channel<T>)c;
            var created = new Channel<T>();
            _channels.Add(typeof(T), created);
            return created;
        }

        public void Subscribe<T>(EventHandler<T> handler) where T : struct => Get<T>().Add(handler);

        public void Unsubscribe<T>(EventHandler<T> handler) where T : struct => Get<T>().Remove(handler);

        /// <summary>Met l'événement en file. Il sera distribué au prochain <see cref="Flush"/>.</summary>
        public void Publish<T>(in T evt) where T : struct
        {
            var c = Get<T>();
            c.Enqueue(evt);
            _order.Enqueue(c);
        }

        /// <summary>Distribue tous les événements en file. Ceux publiés pendant la distribution passent aussi.</summary>
        public void Flush()
        {
            while (_order.Count > 0) _order.Dequeue().DispatchNext();
        }

        /// <summary>Vide les files sans rien distribuer (changement de zone, retour au menu).</summary>
        public void Clear()
        {
            _order.Clear();
            foreach (var c in _channels.Values) c.Clear();
        }

        public int PendingCount => _order.Count;
    }
}
