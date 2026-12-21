using Avalonia.Controls;
using Avalonia.Data.Converters;
using PeerUp.Models;

namespace PeerUp.Views;

public partial class RequestsView : UserControl
{
    public static readonly FuncValueConverter<RequestStatus, bool> IsPendingConverter =
        new(status => status == RequestStatus.Pending);

    public static readonly FuncValueConverter<RequestStatus, bool> IsAcceptedConverter =
        new(status => status == RequestStatus.Accepted);

    public static readonly FuncValueConverter<RequestStatus, bool> IsRejectedConverter =
        new(status => status == RequestStatus.Rejected);

    public static readonly FuncValueConverter<int, bool> IsZeroConverter =
        new(count => count == 0);

    public RequestsView()
    {
        InitializeComponent();
    }
}
