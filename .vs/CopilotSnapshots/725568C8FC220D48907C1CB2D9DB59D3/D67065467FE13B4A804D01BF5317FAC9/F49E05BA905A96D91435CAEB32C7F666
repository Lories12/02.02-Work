using System.Windows;
using HelpDesk.Core;

namespace App02
{
    /// <summary>
    /// Логика взаимодействия для TicketWindow.xaml
    /// </summary>
    public partial class TicketWindow : Window
    {
        public TicketWindow(TicketService service, List<Employee> employees, List<Equipment> equipment, Ticket? ticket,
            List<TicketComment> comments)
        {
            InitializeComponent();
            CommentsList.ItemsSource = comments;
            CommentsPanel.Visibility = ticket is null ? Visibility.Collapsed : Visibility.Visible;
            AuthorBox.ItemsSource = employees;
            EquipmentBox.ItemsSource = equipment;
            PriorityBox.ItemsSource = Enum.GetValues<Priority>();
            ExecutorBox.ItemsSource = employees.Prepend(new Employee(0, "(не назначен)", 0, 0)).ToList();

            AuthorBox.SelectedItem = employees.FirstOrDefault(e => e.Id == ticket?.AuthorId);
            EquipmentBox.SelectedItem = equipment.FirstOrDefault(e => e.Id == ticket?.EquipmentId);
            PriorityBox.SelectedItem = ticket?.Priority ?? Priority.Normal;
            ExecutorBox.SelectedIndex = employees.FindIndex(e => e.Id == ticket?.AssigneeId) + 1;
            TitleBox.Text = ticket?.Title ?? "";
            DescriptionBox.Text = ticket?.Description ?? "";

            SaveButton.Click += async (_, _) => await MainWindow.Run(async () =>
            {
                if (AuthorBox.SelectedItem is not Employee author || EquipmentBox.SelectedItem is not Equipment item)
                    throw new DomainException("Выберите автора и оборудование");
                var executor = ExecutorBox.SelectedItem as Employee;
                var result = new Ticket
                {
                    Id = ticket?.Id ?? 0,
                    AuthorId = author.Id,
                    EquipmentId = item.Id,
                    Title = TitleBox.Text.Trim(),
                    Description = DescriptionBox.Text,
                    Priority = (Priority)PriorityBox.SelectedItem,
                    AssigneeId = executor is { Id: > 0 } ? executor.Id : null
                };
                if (ticket is null) await service.CreateTicketAsync(result);
                else await service.UpdateTicketAsync(result);
                DialogResult = true;
            });
        }
    }
}
