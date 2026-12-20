// ------------------------------------------------------------
// Copyright (c) Jiri Polasek. All rights reserved.
// ------------------------------------------------------------

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;

namespace JPSoftworks.DesktopToolkit.Gallery.UI;

public sealed partial class GalleryPageHeader
{
    internal bool HasExamples => this.ExamplesButton.Flyout is not null;

    public void ClearExamples()
    {
        this.ExamplesButton.Flyout?.Hide();
        this.ExamplesButton.Flyout = null;
        this.ExamplesButton.Visibility = Visibility.Collapsed;
    }

    public void SetExamples(string[] titles, Func<int> current, Action<int> select)
    {
        this.ClearExamples();
        if (titles.Length < 2)
        {
            return;
        }

        var menu = new MenuFlyout { Placement = FlyoutPlacementMode.BottomEdgeAlignedLeft };
        var items = new ToggleMenuFlyoutItem[titles.Length];
        for (var i = 0; i < titles.Length; i++)
        {
            var index = i;
            var item = new ToggleMenuFlyoutItem { Text = titles[i] };
            item.Click += (_, _) => select(index);
            items[i] = item;
            menu.Items.Add(item);
        }

        menu.Opening += (_, _) =>
        {
            var active = current();
            for (var i = 0; i < items.Length; i++)
            {
                items[i].IsChecked = i == active;
            }
        };
        this.ExamplesButton.Flyout = menu;
        this.ExamplesButton.Visibility = Visibility.Visible;
    }

    public void SetExampleList(ScrollViewer scroll, string[] titles, Func<int, UIElement> target, Action<int>? prepare = null)
    {
        const double inset = 8;
        var lastJump = -1;
        this.SetExamples(titles, Current, Jump);

        double Top(int index)
        {
            return target(index).TransformToVisual(scroll).TransformPoint(default).Y;
        }

        int Current()
        {
            // Several short examples can share the last scroll position.
            if (scroll.VerticalOffset >= scroll.ScrollableHeight)
            {
                if (lastJump >= 0 && Top(lastJump) >= inset - 1)
                {
                    return lastJump;
                }

                return scroll.ScrollableHeight > 0 ? titles.Length - 1 : 0;
            }

            for (var index = titles.Length - 1; index > 0; index--)
            {
                if (Top(index) <= inset + 1)
                {
                    return index;
                }
            }

            return 0;
        }

        void Jump(int index)
        {
            prepare?.Invoke(index);
            lastJump = index;
            var offset = index == 0 ? 0 : scroll.VerticalOffset + Top(index) - inset;
            scroll.ChangeView(null, Math.Clamp(offset, 0, scroll.ScrollableHeight), null, disableAnimation: true);
        }
    }
}
