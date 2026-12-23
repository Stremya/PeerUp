using System.Linq;
using Avalonia.Controls;
using Avalonia.Data.Converters;
using Avalonia.Layout;

namespace PeerUp.Views;

public partial class ChatView : UserControl
{
    public static readonly FuncMultiValueConverter<object?, string> MessageAuthorConverter =
        new(values =>
        {
            var list = values.ToList();
            if (list.Count < 2 || list[0] is not int senderId || list[1] is not int currentUserId)
                return "Пользователь";

            if (senderId == currentUserId)
                return "Вы";

            string? companionName = list.Count >= 3 ? list[2] as string : null;
            return !string.IsNullOrWhiteSpace(companionName)
                ? companionName
                : $"Пользователь #{senderId}";
        });

    public static readonly FuncMultiValueConverter<object?, HorizontalAlignment> MessageAlignmentConverter =
        new(values =>
        {
            var list = values.ToList();
            if (list.Count >= 2 && list[0] is int senderId && list[1] is int currentUserId && senderId == currentUserId)
                return HorizontalAlignment.Right;

            return HorizontalAlignment.Left;
        });

    public ChatView()
    {
        InitializeComponent();
    }
}