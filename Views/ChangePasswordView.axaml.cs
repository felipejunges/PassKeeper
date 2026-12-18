using Avalonia;
using Avalonia.Controls;

namespace PassKeeper.Views;

public partial class ChangePasswordView : UserControl
{
    public ChangePasswordView()
    {
        InitializeComponent();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        CurrentPasswordBox.Focus();
    }
}
