using System;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace eDonkeyEgg
{
    /// <summary>轻量的消息与确认弹窗（WinUI ContentDialog 封装）。</summary>
    public static class MessageDialog
    {
        public static async Task ShowInfoAsync(XamlRoot root, string title, string text)
        {
            ContentDialog dialog = new ContentDialog
            {
                XamlRoot = root,
                Title = title,
                Content = text,
                CloseButtonText = "知道了",
                DefaultButton = ContentDialogButton.Close
            };
            await dialog.ShowAsync();
        }

        public static async Task<bool> ConfirmAsync(XamlRoot root, string title, string text,
            string yesText, string noText, bool defaultNo = true)
        {
            ContentDialog dialog = new ContentDialog
            {
                XamlRoot = root,
                Title = title,
                Content = text,
                PrimaryButtonText = yesText,
                CloseButtonText = noText,
                DefaultButton = defaultNo ? ContentDialogButton.Close : ContentDialogButton.Primary
            };
            ContentDialogResult result = await dialog.ShowAsync();
            return result == ContentDialogResult.Primary;
        }
    }
}
