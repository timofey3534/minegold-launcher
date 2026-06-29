using System.Windows;
using System.Windows.Input;

namespace MineGold.Launcher;

public partial class NickSetupWindow : Window
{
    public string ResultNick { get; private set; } = "";

    public NickSetupWindow()
    {
        InitializeComponent();
        Loaded += (_, _) => NickBox.Focus();
    }

    private void OkBtn_Click(object sender, RoutedEventArgs e) => TryConfirm();

    private void NickBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) TryConfirm();
    }

    private void TryConfirm()
    {
        var nick = NickBox.Text.Trim();
        if (nick.Length < 3)
        {
            NickBox.BorderBrush = System.Windows.Media.Brushes.IndianRed;
            return;
        }
        ResultNick = nick;
        DialogResult = true;
        Close();
    }
}
