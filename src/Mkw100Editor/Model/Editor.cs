using System;
using System.Collections.Generic;

namespace Mkw100Editor.Model
{
    /// <summary>The lighting being edited, with undo and redo.</summary>
    public sealed class Editor
    {
        private const int HistoryLimit = 200;
        private static readonly TimeSpan MergeWindow = TimeSpan.FromSeconds(1);

        private readonly LinkedList<LightingState> undo = new LinkedList<LightingState>();
        private readonly Stack<LightingState> redo = new Stack<LightingState>();
        private readonly Func<DateTime> now;
        private string lastKey;
        private DateTime lastEdit;

        public Editor(LightingState state) : this(state, () => DateTime.UtcNow) { }

        public Editor(LightingState state, Func<DateTime> now)
        {
            State = state;
            this.now = now;
        }

        /// <summary>Treat as read-only. Use <see cref="Edit"/> to change it.</summary>
        public LightingState State { get; private set; }

        public bool CanUndo { get { return undo.Count > 0; } }
        public bool CanRedo { get { return redo.Count > 0; } }

        public event EventHandler Changed;

        /// <summary>Changes the lighting as one undo step. Returns false if nothing changed.</summary>
        /// <param name="change">Receives a copy to modify.</param>
        /// <param name="mergeKey">Quick edits in a row with the same key, such as a slider drag, become one step.</param>
        public bool Edit(Action<LightingState> change, string mergeKey = null)
        {
            LightingState next = State.Clone();
            change(next);
            if (next.SameAs(State)) return false;

            DateTime time = now();
            bool merge = mergeKey != null && mergeKey == lastKey && time - lastEdit < MergeWindow && undo.Count > 0;
            if (!merge)
            {
                undo.AddLast(State);
                if (undo.Count > HistoryLimit) undo.RemoveFirst();
            }
            redo.Clear();
            lastKey = mergeKey;
            lastEdit = time;
            Set(next);
            return true;
        }

        public void Undo()
        {
            if (!CanUndo) return;
            redo.Push(State);
            LightingState previous = undo.Last.Value;
            undo.RemoveLast();
            lastKey = null;
            Set(previous);
        }

        public void Redo()
        {
            if (!CanRedo) return;
            undo.AddLast(State);
            lastKey = null;
            Set(redo.Pop());
        }

        private void Set(LightingState state)
        {
            State = state;
            EventHandler handler = Changed;
            if (handler != null) handler(this, EventArgs.Empty);
        }
    }
}
