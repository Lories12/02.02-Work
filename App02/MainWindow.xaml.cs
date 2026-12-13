using System.Windows;
using HelpDesk.Core;
using HelpDesk.Data;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace App02
{
    /// <summary>
    /// Interaction logic for MainWindow.xaml
    /// </summary>
    public partial class MainWindow : Window
    {
        private readonly TicketRepository _tickets;
        private readonly EmployeeRepository _employees;
        private readonly EquipmentRepository _equipment;
        private readonly CommentRepository _comments;
        private readonly TicketService _service;
        private List<Ticket> _all = new();

        public MainWindow()
        {
            InitializeComponent();
            var config = new ConfigurationBuilder().AddUserSecrets<MainWindow>().Build();
            var builder = new NpgsqlDataSourceBuilder(config.GetConnectionString("HelpDesk"));
            builder.UseLoggerFactory(LoggerFactory.Create(b => b.AddDebug()));
            var db = builder.Build();

            _tickets = new TicketRepository(db);
            _employees = new EmployeeRepository(db);
            _equipment = new EquipmentRepository(db);
            _comments = new CommentRepository(db);
            _service = new TicketService(_tickets, _employees);

            StatusFilter.ItemsSource = new object[] { "Все" }.Concat(Enum.GetValues<Status>().Cast<object>()).ToList();
            PriorityFilter.ItemsSource = new object[] { "Все" }.Concat(Enum.GetValues<Priority>().Cast<object>()).ToList();
            StatusFilter.SelectedIndex = PriorityFilter.SelectedIndex = 0;
            EditButton.IsEnabled = false;

            Loaded += async (_, _) => await Run(LoadAsync);
            TicketsGrid.SelectionChanged += (_, _) =>
                EditButton.IsEnabled = TicketsGrid.SelectedItem is Ticket selected &&
                    selected.Status is not Status.Closed and not Status.Cancelled;
            ApplyFilterButton.Click += async (_, _) => await Run(() =>
            {
                ApplyFilter();
                return Task.CompletedTask;
            });
            ResetFilterButton.Click += (_, _) =>
            {
                StatusFilter.SelectedIndex = PriorityFilter.SelectedIndex = AssigneeFilter.SelectedIndex = 0;
                DateFrom.SelectedDate = DateTo.SelectedDate = null;
                ApplyFilter();
            };
            CreateButton.Click += async (_, _) => await Run(() => OpenTicketAsync(null));
            EditButton.Click += async (_, _) => await Run(() => OpenTicketAsync(Selected()));
            StatusButton.Click += async (_, _) => await Run(ChangeStatusAsync);
            AddEmployeeButton.Click += async (_, _) => await Run(AddEmployeeAsync);
            DeleteEmployeeButton.Click += async (_, _) => await Run(async () =>
            {
                if (EmployeesGrid.SelectedItem is not Employee e) throw new DomainException("Выберите сотрудника");
                await _service.SoftDeleteEmployeeAsync(e.Id);
                await LoadAsync();
            });
            AddEquipmentButton.Click += async (_, _) => await Run(AddEquipmentAsync);
            DeleteEquipmentButton.Click += async (_, _) => await Run(async () =>
            {
                if (EquipmentGrid.SelectedItem is not Equipment q) throw new DomainException("Выберите оборудование");
                await _equipment.SoftDeleteAsync(q.Id);
                await LoadAsync();
            });
            ReportButton.Click += async (_, _) => await Run(async () =>
            {
                StatsGrid.ItemsSource = await _service.GetStatisticsAsync();
                OverdueGrid.ItemsSource = await _service.GetOverdueTicketsAsync();
                var avg = await _service.GetAverageResolutionTimeAsync();
                AverageTimeText.Text = "Среднее время решения: " + (avg is { } a ? $"{a.TotalHours:F1} ч" : "нет данных");
            });
        }

        // Ошибки показываются пользователю понятным сообщением
        public static async Task Run(Func<Task> action)
        {
            try { await action(); }
            catch (Exception ex) when (ex is DomainException or NotFoundException) { MessageBox.Show(ex.Message, "Внимание"); }
            catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.UniqueViolation) { MessageBox.Show("Такая запись уже есть", "Внимание"); }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(ex);
                MessageBox.Show("Не удалось выполнить операцию. Проверьте подключение к базе.", "Ошибка");
            }
        }

        private async Task LoadAsync()
        {
            var selectedAssigneeId = (AssigneeFilter.SelectedItem as Employee)?.Id;
            _all = await _tickets.GetAllAsync();
            var employees = await _employees.GetAllAsync();
            EmployeesGrid.ItemsSource = employees;
            EquipmentGrid.ItemsSource = await _equipment.GetAllAsync();
            AssigneeFilter.ItemsSource = employees.Prepend(new Employee(0, "Все", 0, 0)).ToList();
            AssigneeFilter.SelectedItem = employees.FirstOrDefault(e => e.Id == selectedAssigneeId) ??
                (Employee)AssigneeFilter.Items[0];
            RoleBox.ItemsSource = await _employees.GetRolesAsync();
            EmployeeSubdivisionBox.ItemsSource = EquipmentSubdivisionBox.ItemsSource = await _employees.GetSubdivisionsAsync();
            ApplyFilter();
        }

        private void ApplyFilter()
        {
            if (DateFrom.SelectedDate is { } fromDate && DateTo.SelectedDate is { } toDate && fromDate.Date > toDate.Date)
                throw new DomainException("Дата «С» не может быть позже даты «по»");

            IEnumerable<Ticket> q = _all;
            if (StatusFilter.SelectedItem is Status s) q = q.Where(t => t.Status == s);
            if (PriorityFilter.SelectedItem is Priority p) q = q.Where(t => t.Priority == p);
            if (AssigneeFilter.SelectedItem is Employee { Id: > 0 } e) q = q.Where(t => t.AssigneeId == e.Id);
            if (DateFrom.SelectedDate is { } from) q = q.Where(t => t.CreatedAt.LocalDateTime >= from);
            if (DateTo.SelectedDate is { } to) q = q.Where(t => t.CreatedAt.LocalDateTime < to.AddDays(1));
            TicketsGrid.ItemsSource = q.ToList();
        }

        private Ticket Selected() => TicketsGrid.SelectedItem as Ticket ?? throw new DomainException("Выберите заявку");

        private async Task OpenTicketAsync(Ticket? ticket)
        {
            var equipment = await _equipment.GetAllAsync();
            if (ticket is not null && equipment.All(q => q.Id != ticket.EquipmentId) &&
                await _equipment.GetByIdAsync(ticket.EquipmentId) is { } deletedEquipment)
                equipment.Add(deletedEquipment);

            var comments = ticket is null ? new List<TicketComment>() : await _comments.GetByTicketAsync(ticket.Id);
            var window = new TicketWindow(_service, await _employees.GetAllAsync(), equipment, ticket, comments) { Owner = this };
            if (window.ShowDialog() == true) await LoadAsync();
        }

        private async Task ChangeStatusAsync()
        {
            var window = new StatusWindow(_service, _comments, Selected(), await _employees.GetAllAsync()) { Owner = this };
            if (window.ShowDialog() == true) await LoadAsync();
        }

        private async Task AddEmployeeAsync()
        {
            if (string.IsNullOrWhiteSpace(EmployeeNameBox.Text) || RoleBox.SelectedItem is not Named role ||
                EmployeeSubdivisionBox.SelectedItem is not Named sub) throw new DomainException("Заполните все поля сотрудника");
            await _employees.AddAsync(new Employee(0, EmployeeNameBox.Text.Trim(), role.Id, sub.Id));
            EmployeeNameBox.Clear();
            await LoadAsync();
        }

        private async Task AddEquipmentAsync()
        {
            if (string.IsNullOrWhiteSpace(InventoryBox.Text) || string.IsNullOrWhiteSpace(EquipmentNameBox.Text) ||
                EquipmentSubdivisionBox.SelectedItem is not Named sub) throw new DomainException("Заполните все поля оборудования");
            await _equipment.AddAsync(new Equipment(0, InventoryBox.Text.Trim(), EquipmentNameBox.Text.Trim(), sub.Id));
            InventoryBox.Clear();
            EquipmentNameBox.Clear();
            await LoadAsync();
        }
    }
}