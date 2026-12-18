using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using PassKeeper.Models;

namespace PassKeeper.Views;

public partial class VaultView : UserControl
{
    private const double NeighbourEdge = 30;

    public VaultView()
    {
        InitializeComponent();
        EntryList.ContainerPrepared += (_, e) => SetTabOrder(e.Container, e.Index);
        EntryList.ContainerIndexChanged += (_, e) => SetTabOrder(e.Container, e.NewIndex);
        EntryList.AddHandler(GotFocusEvent, OnEntryFocused);
    }

    // The list reuses cards as it scrolls, so their order in the visual tree is not the order on screen.
    private static void SetTabOrder(Control card, int index)
    {
        KeyboardNavigation.SetTabNavigation(card, KeyboardNavigationMode.Local);
        KeyboardNavigation.SetTabIndex(card, index);
    }

    // Only the cards on screen exist, so Tab would leave the list at the last of them. Showing the edge of
    // the next card creates it. Not for clicks: scrolling would move the card away from under the pointer.
    private void OnEntryFocused(object? sender, GotFocusEventArgs e)
    {
        if (e.NavigationMethod == NavigationMethod.Tab
            && e.Source is Control { DataContext: VaultEntry entry }
            && EntryList.ContainerFromItem(entry) is { } card)
            card.BringIntoView(new Rect(card.Bounds.Size).Inflate(new Thickness(0, NeighbourEdge)));
    }
}
