using UnityEngine.UIElements;

namespace Ceui.Runtime
{
    public enum UiAlignment
    {
        Start,
        Center,
        End,
        Stretch,
    }

    public static class UiLayout
    {
        public static VisualElement Row(params VisualElement[] children) =>
            Container(FlexDirection.Row, children);

        public static VisualElement Column(params VisualElement[] children) =>
            Container(FlexDirection.Column, children);

        public static VisualElement Stack(params VisualElement[] children)
        {
            var stack = new VisualElement();
            foreach (var child in children)
            {
                Fill(child);
                stack.Add(child);
            }
            return stack;
        }

        public static VisualElement Padding(VisualElement child, float horizontal, float vertical)
        {
            var padded = Column(child);
            padded.style.paddingLeft = horizontal;
            padded.style.paddingRight = horizontal;
            padded.style.paddingTop = vertical;
            padded.style.paddingBottom = vertical;
            return padded;
        }

        public static VisualElement Container(VisualElement child, float horizontal = 0, float vertical = 0) =>
            Padding(child, horizontal, vertical);

        public static VisualElement Expanded(VisualElement child, float weight = 1)
        {
            if (weight <= 0 || float.IsNaN(weight) || float.IsInfinity(weight))
                throw new System.ArgumentOutOfRangeException(nameof(weight));
            var wrapper = Column(child);
            wrapper.style.flexGrow = weight;
            wrapper.style.flexBasis = 0;
            return wrapper;
        }

        public static VisualElement AlignCenter(VisualElement child) =>
            Align(child, UiAlignment.Center, UiAlignment.Center);

        public static VisualElement Align(VisualElement child, UiAlignment horizontal, UiAlignment vertical)
        {
            var wrapper = Column(child);
            wrapper.style.alignItems = horizontal == UiAlignment.Stretch ? UnityEngine.UIElements.Align.Stretch :
                horizontal == UiAlignment.Center ? UnityEngine.UIElements.Align.Center :
                horizontal == UiAlignment.End ? UnityEngine.UIElements.Align.FlexEnd : UnityEngine.UIElements.Align.FlexStart;
            wrapper.style.justifyContent = vertical == UiAlignment.Center ? Justify.Center :
                vertical == UiAlignment.End ? Justify.FlexEnd : Justify.FlexStart;
            if (vertical == UiAlignment.Stretch)
                child.style.flexGrow = 1;
            return wrapper;
        }


        private static VisualElement Container(FlexDirection direction, VisualElement[] children)
        {
            var element = new VisualElement();
            element.style.flexDirection = direction;
            element.style.minWidth = 0;
            element.style.minHeight = 0;
            foreach (var child in children)
                element.Add(child);
            return element;
        }

        internal static void Fill(VisualElement element)
        {
            element.style.position = Position.Absolute;
            element.style.left = 0;
            element.style.right = 0;
            element.style.top = 0;
            element.style.bottom = 0;
        }

        internal static void Corners(VisualElement element, float radius)
        {
            element.style.borderTopLeftRadius = radius;
            element.style.borderTopRightRadius = radius;
            element.style.borderBottomLeftRadius = radius;
            element.style.borderBottomRightRadius = radius;
        }

        internal static void Border(VisualElement element, float width, StyleColor color)
        {
            element.style.borderTopWidth = width;
            element.style.borderRightWidth = width;
            element.style.borderBottomWidth = width;
            element.style.borderLeftWidth = width;
            element.style.borderTopColor = color;
            element.style.borderRightColor = color;
            element.style.borderBottomColor = color;
            element.style.borderLeftColor = color;
        }
    }
}
