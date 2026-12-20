using System.IO;
using Microsoft.Win32;
using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace ZSshManager;

internal sealed class SshKeyManagerWindow : Window
{
    public SshKeyManagerWindow()
    {
        Title = "SSH key manager"; Width = 540; Height = 330; MinWidth = 500; MinHeight = 300;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = Brush("#09070C"); Foreground = Brush("#FFF6FB");
        var root = new StackPanel { Margin = new Thickness(22) };
        root.Children.Add(new TextBlock { Text = "SSH KEY MANAGER", FontSize = 11, FontWeight = FontWeights.Bold, Foreground = Brush("#FF75B8") });
        root.Children.Add(new TextBlock { Text = "Generate an RSA key pair", FontSize = 23, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 5, 0, 12) });
        root.Children.Add(new TextBlock { Text = "Creates a 3072-bit RSA private key in PEM format and a matching OpenSSH .pub file. Add the public key to the remote account's ~/.ssh/authorized_keys file, then select the private key in your saved host profile.", TextWrapping = TextWrapping.Wrap, Foreground = Brush("#D2BCCD"), Margin = new Thickness(0, 0, 0, 18) });
        var comment = new TextBox { Text = Environment.UserName + "@ZMultiTool", Height = 34, Padding = new Thickness(9, 6, 9, 6), Background = Brush("#281925"), Foreground = Brush("#FFF6FB"), BorderBrush = Brush("#4E2B41") };
        root.Children.Add(new TextBlock { Text = "PUBLIC KEY COMMENT", FontSize = 10, Foreground = Brush("#D2BCCD"), Margin = new Thickness(0, 0, 0, 5) });
        root.Children.Add(comment);
        root.Children.Add(new TextBlock { Text = "The private key will be encrypted with a passphrase before it is saved. Keep the passphrase separate from the key file.", TextWrapping = TextWrapping.Wrap, Foreground = Brush("#D7B77B"), Margin = new Thickness(0, 13, 0, 18) });
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        var close = new Button { Content = "Close", Width = 90, Height = 36, Margin = new Thickness(0, 0, 8, 0), Background = Brush("#281925"), Foreground = Foreground };
        close.Click += (_, _) => Close();
        var generate = new Button { Content = "Generate key pair…", Width = 155, Height = 36, Background = Brush("#AC105C"), Foreground = Brushes.White, FontWeight = FontWeights.SemiBold };
        generate.Click += (_, _) => Generate(comment.Text);
        buttons.Children.Add(close); buttons.Children.Add(generate); root.Children.Add(buttons); Content = root;
    }

    private void Generate(string comment)
    {
        var dialog = new SaveFileDialog { Title = "Save SSH private key", FileName = "id_rsa_zmulti", DefaultExt = ".pem", Filter = "PEM private key (*.pem)|*.pem|All files (*.*)|*.*", AddExtension = true };
        if (dialog.ShowDialog(this) != true) return;
        var passphrasePrompt = new SecretPromptWindow("Choose a passphrase to encrypt the new private key") { Owner = this };
        if (passphrasePrompt.ShowDialog() != true) return;
        try
        {
            using var rsa = RSA.Create(3072);
            var privatePem = rsa.ExportEncryptedPkcs8PrivateKeyPem(passphrasePrompt.Secret,
                new PbeParameters(PbeEncryptionAlgorithm.Aes256Cbc, HashAlgorithmName.SHA256, 210_000));
            var publicLine = BuildOpenSshPublicKey(rsa, string.IsNullOrWhiteSpace(comment) ? "ZMultiTool" : comment.Trim());
            File.WriteAllText(dialog.FileName, privatePem, new UTF8Encoding(false));
            File.WriteAllText(dialog.FileName + ".pub", publicLine + Environment.NewLine, new UTF8Encoding(false));
            MessageBox.Show(this, $"SSH key pair created. The private key is encrypted with the passphrase you supplied.\n\nPrivate key:\n{dialog.FileName}\n\nPublic key:\n{dialog.FileName}.pub\n\nAdd the public key to the remote account's authorized_keys file. Keep the private key and passphrase secret.", "SSH key generated", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex) { MessageBox.Show(this, "Could not generate the SSH key: " + ex.Message, "Key generation failed", MessageBoxButton.OK, MessageBoxImage.Error); }
    }

    private static string BuildOpenSshPublicKey(RSA rsa, string comment)
    {
        var p = rsa.ExportParameters(false);
        using var stream = new MemoryStream();
        WriteField(stream, Encoding.ASCII.GetBytes("ssh-rsa"));
        WriteMpint(stream, p.Exponent!);
        WriteMpint(stream, p.Modulus!);
        return "ssh-rsa " + Convert.ToBase64String(stream.ToArray()) + " " + comment.Replace('\r', ' ').Replace('\n', ' ');
    }

    private static void WriteMpint(Stream stream, byte[] value)
    {
        var first = 0; while (first < value.Length - 1 && value[first] == 0) first++;
        var needsZero = (value[first] & 0x80) != 0;
        var length = value.Length - first + (needsZero ? 1 : 0);
        Span<byte> size = stackalloc byte[4]; BinaryPrimitives.WriteInt32BigEndian(size, length); stream.Write(size);
        if (needsZero) stream.WriteByte(0);
        stream.Write(value, first, value.Length - first);
    }

    private static void WriteField(Stream stream, byte[] value)
    {
        Span<byte> size = stackalloc byte[4]; BinaryPrimitives.WriteInt32BigEndian(size, value.Length); stream.Write(size); stream.Write(value);
    }

    private static SolidColorBrush Brush(string value) => new((Color)ColorConverter.ConvertFromString(value)!);
}
