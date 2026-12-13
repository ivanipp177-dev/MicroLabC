using System.Windows;
using MicroLab.Session;

namespace MicroLab.App;

public partial class SessionEventLogWindow : Window
{
    public SessionEventLogWindow(string title, IEnumerable<SessionEvent> events)
    {
        InitializeComponent();
        SessionTitle.Text = title;
        EventsGrid.ItemsSource = events;
    }
}
