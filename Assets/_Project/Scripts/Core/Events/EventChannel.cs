using System;
using System.Collections.Generic;

namespace Toypocalypse.Core
{
    /// <summary>
    /// Typed event channel owned by the composition root and handed to the systems that need it.
    /// Raising does not allocate. Listeners may unsubscribe while the event is being raised.
    /// </summary>
    public sealed class EventChannel<T>
    {
        private readonly List<Action<T>> listeners = new List<Action<T>>(8);
        private int raiseDepth;
        private bool hasRemovals;

        public void Subscribe(Action<T> listener)
        {
            if (listener == null)
            {
                throw new ArgumentNullException(nameof(listener));
            }

            listeners.Add(listener);
        }

        public void Unsubscribe(Action<T> listener)
        {
            int index = listeners.IndexOf(listener);
            if (index < 0)
            {
                return;
            }

            if (raiseDepth > 0)
            {
                // Removing during a raise would shift indices; null it and compact afterwards.
                listeners[index] = null;
                hasRemovals = true;
            }
            else
            {
                listeners.RemoveAt(index);
            }
        }

        public void Raise(T value)
        {
            raiseDepth++;
            try
            {
                // Listeners added during the raise are not called until the next raise.
                int count = listeners.Count;
                for (int i = 0; i < count; i++)
                {
                    listeners[i]?.Invoke(value);
                }
            }
            finally
            {
                raiseDepth--;
                if (raiseDepth == 0 && hasRemovals)
                {
                    listeners.RemoveAll(l => l == null);
                    hasRemovals = false;
                }
            }
        }

        public void Clear()
        {
            listeners.Clear();
            hasRemovals = false;
        }
    }
}
