using System.Windows;
using HelpDesk.Core;
using HelpDesk.Data;

namespace App02
{
    /// <summary>
    /// Логика взаимодействия для StatusWindow.xaml
    /// </summary>
    public partial class StatusWindow : Window
    {
        public StatusWindow(TicketService service, CommentRepository comments, Ticket ticket, List<Employee> employees)
        {
            InitializeComponent();
            CurrentStatusText.Text = $"Заявка №{ticket.Id}. Текущий статус: {ticket.Status}";
            NewStatusBox.ItemsSource = Enum.GetValues<Status>();
            ChangedByBox.ItemsSource = employees;

            ChangeButton.Click += async (_, _) => await MainWindow.Run(async () =>
            {
                if (NewStatusBox.SelectedItem is not Status status || ChangedByBox.SelectedItem is not Employee who)
                    throw new DomainException("Выберите новый статус и сотрудника");
                await service.ChangeStatusAsync(ticket.Id, status, who.Id);
                if (!string.IsNullOrWhiteSpace(CommentBox.Text))
                    await comments.AddAsync(ticket.Id, who.Id, CommentBox.Text.Trim());
                DialogResult = true;
            });
        }
    }
}
