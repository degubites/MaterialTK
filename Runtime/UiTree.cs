using System;
using System.Collections.Generic;
using UnityEngine.UIElements;

namespace Ceui.Runtime
{
    public sealed class UiDescription
    {
        private UiDescription(Type type, string key, Func<VisualElement> make,
            Action<VisualElement> update, UiDescription[] children)
        {
            Type = type;
            Key = key;
            Make = make;
            Update = update;
            Children = Array.AsReadOnly((UiDescription[])children.Clone());
        }

        public string Key { get; }
        public IReadOnlyList<UiDescription> Children { get; }

        internal Type Type { get; }
        internal Func<VisualElement> Make { get; }
        internal Action<VisualElement> Update { get; }

        public static UiDescription For<T>(string key, Func<T> create, Action<T> update = null,
            params UiDescription[] children) where T : VisualElement
        {
            if (create == null)
                throw new ArgumentNullException(nameof(create));
            if (children == null)
                throw new ArgumentNullException(nameof(children));
            return new UiDescription(typeof(T), key, () => create(),
                update == null ? (Action<VisualElement>)null : element => update((T)element), children);
        }
    }

    public sealed class UiTree : IDisposable
    {
        private sealed class Mounted
        {
            internal Mounted(UiDescription node, VisualElement element)
            {
                Node = node;
                Element = element;
            }

            internal UiDescription Node;
            internal readonly VisualElement Element;
            internal List<Mounted> Children = new List<Mounted>();
        }

        private readonly VisualElement mount;
        private List<Mounted> roots = new List<Mounted>();
        private UiDescription[] pending;
        private bool rendering;
        private bool disposed;
        private bool disposeRequested;

        public UiTree(VisualElement mount)
        {
            this.mount = mount ?? throw new ArgumentNullException(nameof(mount));
        }

        public void Render(params UiDescription[] children)
        {
            if (disposed || disposeRequested)
                throw new ObjectDisposedException(nameof(UiTree));
            if (children == null)
                throw new ArgumentNullException(nameof(children));

            Validate(children);
            pending = (UiDescription[])children.Clone();
            if (rendering)
                return;

            rendering = true;
            try
            {
                while (pending != null && !disposeRequested)
                {
                    var next = pending;
                    pending = null;
                    roots = Reconcile(mount, roots, next);
                }
            }
            finally
            {
                rendering = false;
                pending = null;
                if (disposeRequested)
                    Dispose();
            }
        }

        private static void Validate(IReadOnlyList<UiDescription> children)
        {
            var keys = new HashSet<string>(StringComparer.Ordinal);
            foreach (var child in children)
            {
                if (child == null)
                    throw new ArgumentException("A view description cannot contain a null child.");
                if (child.Key != null && !keys.Add(child.Key))
                    throw new ArgumentException($"Duplicate sibling key '{child.Key}'.");
                Validate(child.Children);
            }
        }

        private static List<Mounted> Reconcile(VisualElement parent, List<Mounted> current,
            IReadOnlyList<UiDescription> descriptions)
        {
            var keyed = new Dictionary<string, Mounted>(StringComparer.Ordinal);
            foreach (var child in current)
            {
                if (child.Node.Key != null)
                    keyed.Add(child.Node.Key, child);
            }

            var ordered = new List<Mounted>(descriptions.Count);
            var created = new List<Mounted>();
            var retained = new HashSet<Mounted>();
            try
            {
                for (var index = 0; index < descriptions.Count; index++)
                {
                    var description = descriptions[index];
                    var child = FindMatch(current, keyed, description, index);
                    if (child == null)
                    {
                        var element = description.Make() ??
                            throw new InvalidOperationException("The view factory returned null.");
                        if (element.parent != null)
                            throw new InvalidOperationException("A view factory must return an unmounted element.");
                        child = new Mounted(description, element);
                        created.Add(child);
                    }
                    else
                    {
                        retained.Add(child);
                    }
                    description.Update?.Invoke(child.Element);
                    child.Children = Reconcile(child.Element, child.Children, description.Children);
                    child.Node = description;
                    ordered.Add(child);
                }
            }
            catch
            {
                foreach (var child in created)
                    Unmount(child);
                throw;
            }

            foreach (var child in current)
            {
                if (!retained.Contains(child))
                    Unmount(child);
            }
            PlaceChildren(parent, ordered);
            return ordered;
        }

        private static Mounted FindMatch(List<Mounted> current, Dictionary<string, Mounted> keyed,
            UiDescription description, int index)
        {
            Mounted candidate = null;
            if (description.Key != null)
                keyed.TryGetValue(description.Key, out candidate);
            else if (index < current.Count && current[index].Node.Key == null)
                candidate = current[index];

            return candidate?.Node.Type == description.Type ? candidate : null;
        }

        private static void PlaceChildren(VisualElement parent, List<Mounted> ordered)
        {
            var container = parent.contentContainer;
            VisualElement following = null;
            for (var index = ordered.Count - 1; index >= 0; index--)
            {
                var element = ordered[index].Element;
                if (element.parent != container)
                    parent.Add(element);

                var currentIndex = container.hierarchy.IndexOf(element);
                if (following == null)
                {
                    if (currentIndex != container.hierarchy.childCount - 1)
                        element.BringToFront();
                }
                else if (currentIndex + 1 != container.hierarchy.IndexOf(following))
                {
                    element.PlaceBehind(following);
                }
                following = element;
            }
        }

        private static void Unmount(Mounted child)
        {
            foreach (var descendant in child.Children)
                Unmount(descendant);
            child.Children.Clear();
            if (child.Element is IDisposable disposable)
                disposable.Dispose();
            child.Element.RemoveFromHierarchy();
        }

        public void Dispose()
        {
            if (disposed)
                return;
            if (rendering)
            {
                disposeRequested = true;
                return;
            }

            disposed = true;
            foreach (var child in roots)
                Unmount(child);
            roots.Clear();
        }
    }
}
