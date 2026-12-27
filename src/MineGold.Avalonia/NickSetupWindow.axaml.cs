using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;

namespace MineGold.Avalonia;

public partial class NickSetupWindow : Window
{
    public string ResultNick { get; private set; } = "";

    public NickSetupWindow()
    {
        InitializeComponent();
        Opened += (_, _) => NickBox.Focus();
        OkBtn.Click += OkBtn_Click;
        NickBox.KeyDown += NickBox_KeyDown;
    }

    private void OkBtn_Click(object? sender, RoutedEventArgs e) => TryConfirm();

    private void NickBox_KeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) TryConfirm();
    }

    private void TryConfirm()
    {
        var nick = NickBox.Text?.Trim() ?? "";
        if (nick.Length < 3)
        {
            NickBox.BorderBrush = new SolidColorBrush(Colors.IndianRed);
            return;
        }
        ResultNick = nick;
        Close(true);
    }
}
