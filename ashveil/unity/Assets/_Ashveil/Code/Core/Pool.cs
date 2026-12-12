using System;
using System.Collections.Generic;

namespace Ashveil.Core
{
    /// <summary>
    /// Pool générique. Préchauffé pendant la transition de zone, jamais rempli en plein combat :
    /// le budget est de 0 octet alloué par image.
    /// </summary>
    public sealed class Pool<T> where T : class
    {
        readonly Stack<T> _free;
        readonly Func<T> _create;
        readonly Action<T> _onGet;
        readonly Action<T> _onRelease;

        public int CountFree => _free.Count;

        /// <summary>Objets créés hors préchauffage. Doit rester à 0 en combat ; un test PlayMode le vérifie.</summary>
        public int CreatedOnDemand { get; private set; }

        public Pool(Func<T> create, Action<T> onGet = null, Action<T> onRelease = null, int capacity = 32)
        {
            _create = create ?? throw new ArgumentNullException(nameof(create));
            _onGet = onGet;
            _onRelease = onRelease;
            _free = new Stack<T>(capacity);
        }

        public void Prewarm(int count)
        {
            for (int i = 0; i < count; i++) _free.Push(_create());
        }

        public T Get()
        {
            T item;
            if (_free.Count > 0) item = _free.Pop();
            else
            {
                item = _create();
                CreatedOnDemand++;
            }
            _onGet?.Invoke(item);
            return item;
        }

        public void Release(T item)
        {
            _onRelease?.Invoke(item);
            _free.Push(item);
        }
    }
}
