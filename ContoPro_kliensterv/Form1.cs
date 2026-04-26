using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace ContoPro_kliensterv
{
    public partial class Form1 : Form
    {
        // ===== UI ELEMEK (táblák) =====
        private readonly DataGridView _accountantsGrid = new();   // könyvelõk lista
        private readonly DataGridView _customersGrid = new();     // ügyfelek és becsült terhelés
        private readonly DataGridView _assignmentsGrid = new();   // aktív hozzárendelések

        // ===== GOMBOK =====
        private readonly Button _syncButton = new();              // késõbbi API szinkron
        private readonly Button _addAccountantButton = new();     // új könyvelõ felvétele
        private readonly Button _assignButton = new();            // ügyfél hozzárendelése
        private readonly Button _recalculateButton = new();       // kapacitás újraszámítás

        // ===== SEGÉD UI ELEMEK =====
        private readonly Label _summaryLabel = new();             // összesítõ felirat
        private readonly ComboBox _accountantSelector = new();    // könyvelõ választó
        private readonly ComboBox _customerSelector = new();      // ügyfél választó

        // ===== ADATKÖTÉS =====
        private readonly BindingSource _accountantsSource = new();
        private readonly BindingSource _customersSource = new();
        private readonly BindingSource _assignmentsSource = new();

        // ===== IDEIGLENES ADATTÁROLÁS (mock adatok) =====
        private readonly List<Accountant> _accountants = new();
        private readonly List<CustomerWorkload> _customers = new();
        private readonly List<AssignmentRow> _assignments = new();

        public Form1()
        {
            InitializeComponent();

            // A designeres üres formot lecseréljük saját, kódból épített felületre
            Controls.Clear();

            Text = "ContoPro - Kliensalkalmazás terv";
            StartPosition = FormStartPosition.CenterScreen;
            MinimumSize = new Size(1200, 760);
            Width = 1280;
            Height = 820;

            // Fõ elrendezés létrehozása
            InitializeLayout();

            // Teszt adatok betöltése
            SeedMockData();

            // Adatok hozzákötése a táblákhoz és legördülõkhöz
            BindData();

            // Kezdõ összesítés
            RefreshSummary();
        }

        // ===== FÕ UI FELÉPÍTÉSE =====
        private void InitializeLayout()
        {
            var root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 3,
                Padding = new Padding(12)
            };

            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            Controls.Add(root);

            // ===== FEJLÉC: gombok + összesítõ =====
            var headerPanel = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = true,
                Padding = new Padding(0, 0, 0, 8)
            };

            _syncButton.Text = "API szinkron";
            _syncButton.AutoSize = true;
            _syncButton.Click += (_, _) =>
            {
                MessageBox.Show(
                    "Ide kerül majd a Hotcakes / DNN API hívás a termékek és rendelések frissítésére.",
                    "Fejlesztés alatt",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
            };

            _addAccountantButton.Text = "Könyvelõ hozzáadása";
            _addAccountantButton.AutoSize = true;
            _addAccountantButton.Click += (_, _) => AddMockAccountant();

            _recalculateButton.Text = "Kapacitás újraszámítása";
            _recalculateButton.AutoSize = true;
            _recalculateButton.Click += (_, _) => RecalculateAssignments();

            _summaryLabel.AutoSize = true;
            _summaryLabel.Padding = new Padding(12, 8, 0, 0);

            headerPanel.Controls.Add(_syncButton);
            headerPanel.Controls.Add(_addAccountantButton);
            headerPanel.Controls.Add(_recalculateButton);
            headerPanel.Controls.Add(_summaryLabel);

            root.Controls.Add(headerPanel, 0, 0);

            // ===== TARTALMI RÉSZ: 2x2 blokk =====
            var content = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 2
            };

            content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            content.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
            content.RowStyles.Add(new RowStyle(SizeType.Percent, 50));

            content.Controls.Add(CreateGroup("Könyvelõk", ConfigureAccountantsGrid()), 0, 0);
            content.Controls.Add(CreateGroup("Ügyfelek és becsült terhelés", ConfigureCustomersGrid()), 1, 0);
            content.Controls.Add(CreateGroup("Hozzárendelés", CreateAssignmentPanel()), 0, 1);
            content.Controls.Add(CreateGroup("Aktív hozzárendelések", ConfigureAssignmentsGrid()), 1, 1);

            root.Controls.Add(content, 0, 1);

            // ===== LÁBLÉC =====
            var footer = new Label
            {
                Text = "Elsõ WinForms váz mock adatokkal. Következõ lépés: API kliens és SQLite integráció.",
                Dock = DockStyle.Fill,
                AutoSize = true,
                Padding = new Padding(0, 8, 0, 0)
            };

            root.Controls.Add(footer, 0, 2);
        }

        // ===== KÖNYVELÕK TÁBLA =====
        private Control ConfigureAccountantsGrid()
        {
            ConfigureGrid(_accountantsGrid);
            _accountantsGrid.AutoGenerateColumns = false;

            _accountantsGrid.Columns.Add(TextColumn("Name", "Név"));
            _accountantsGrid.Columns.Add(TextColumn("Email", "E-mail"));
            _accountantsGrid.Columns.Add(TextColumn("MonthlyCapacityHours", "Havi kapacitás"));
            _accountantsGrid.Columns.Add(TextColumn("AssignedHours", "Kiosztott órák"));
            _accountantsGrid.Columns.Add(TextColumn("RemainingHours", "Szabad órák"));

            return _accountantsGrid;
        }

        // ===== ÜGYFELEK TÁBLA =====
        private Control ConfigureCustomersGrid()
        {
            ConfigureGrid(_customersGrid);
            _customersGrid.AutoGenerateColumns = false;

            _customersGrid.Columns.Add(TextColumn("CompanyName", "Ügyfél"));
            _customersGrid.Columns.Add(TextColumn("ServiceName", "Szolgáltatás"));
            _customersGrid.Columns.Add(TextColumn("EstimatedHours", "Becsült óra"));
            _customersGrid.Columns.Add(TextColumn("AssignedAccountantName", "Könyvelõ"));

            return _customersGrid;
        }

        // ===== HOZZÁRENDELÉSEK TÁBLA =====
        private Control ConfigureAssignmentsGrid()
        {
            ConfigureGrid(_assignmentsGrid);
            _assignmentsGrid.AutoGenerateColumns = false;

            _assignmentsGrid.Columns.Add(TextColumn("AccountantName", "Könyvelõ"));
            _assignmentsGrid.Columns.Add(TextColumn("CustomerName", "Ügyfél"));
            _assignmentsGrid.Columns.Add(TextColumn("EstimatedHours", "Óra / hó"));
            _assignmentsGrid.Columns.Add(TextColumn("AssignedAt", "Hozzárendelve"));

            return _assignmentsGrid;
        }

        // ===== HOZZÁRENDELÕ PANEL =====
        private Control CreateAssignmentPanel()
        {
            var panel = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 4,
                Padding = new Padding(8)
            };

            panel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

            panel.Controls.Add(new Label { Text = "Könyvelõ:", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 0);
            panel.Controls.Add(_accountantSelector, 1, 0);

            panel.Controls.Add(new Label { Text = "Ügyfél:", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 1);
            panel.Controls.Add(_customerSelector, 1, 1);

            _accountantSelector.DropDownStyle = ComboBoxStyle.DropDownList;
            _customerSelector.DropDownStyle = ComboBoxStyle.DropDownList;
            _accountantSelector.Dock = DockStyle.Top;
            _customerSelector.Dock = DockStyle.Top;

            _assignButton.Text = "Hozzárendelés mentése";
            _assignButton.AutoSize = true;
            _assignButton.Click += (_, _) => SaveAssignment();

            panel.Controls.Add(_assignButton, 1, 2);

            var help = new Label
            {
                AutoSize = true,
                MaximumSize = new Size(450, 0),
                Text = "Itt lehet a webshopból lekért ügyfeleket könyvelõkhöz rendelni. A kiválasztott ügyfél becsült havi terhelése automatikusan beleszámít a könyvelõ kapacitásába."
            };

            panel.Controls.Add(help, 1, 3);

            return panel;
        }

        // ===== GROUPBOX GYÁRTÓ =====
        private GroupBox CreateGroup(string title, Control content)
        {
            var group = new GroupBox
            {
                Text = title,
                Dock = DockStyle.Fill,
                Padding = new Padding(10)
            };

            content.Dock = DockStyle.Fill;
            group.Controls.Add(content);
            return group;
        }

        // ===== TÁBLA ALAPBEÁLLÍTÁS =====
        private static void ConfigureGrid(DataGridView grid)
        {
            grid.Dock = DockStyle.Fill;
            grid.ReadOnly = true;
            grid.AllowUserToAddRows = false;
            grid.AllowUserToDeleteRows = false;
            grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            grid.RowHeadersVisible = false;
        }

        // ===== OSZLOP SEGÉD =====
        private static DataGridViewTextBoxColumn TextColumn(string property, string header)
        {
            return new DataGridViewTextBoxColumn
            {
                DataPropertyName = property,
                HeaderText = header,
                Name = property
            };
        }

        // ===== KEZDÕ TESZTADATOK =====
        private void SeedMockData()
        {
            _accountants.AddRange(new[]
            {
                new Accountant { Id = 1, Name = "Kiss Anna", Email = "anna@contopro.hu", MonthlyCapacityHours = 160 },
                new Accountant { Id = 2, Name = "Nagy Bence", Email = "bence@contopro.hu", MonthlyCapacityHours = 140 }
            });

            _customers.AddRange(new[]
            {
                new CustomerWorkload { Id = 101, CompanyName = "Alfa Kft.", ServiceName = "Kft könyvelés (100 számláig)", EstimatedHours = 6 },
                new CustomerWorkload { Id = 102, CompanyName = "Beta Bt.", ServiceName = "Bt könyvelés", EstimatedHours = 4 },
                new CustomerWorkload { Id = 103, CompanyName = "Gamma EV", ServiceName = "Egyéni vállalkozó könyvelése", EstimatedHours = 3 },
                new CustomerWorkload { Id = 104, CompanyName = "Delta Kft.", ServiceName = "Bérszámfejtés", EstimatedHours = 2 }
            });
        }

        // ===== ADATOK KÖTÉSE A UI-HOZ =====
        private void BindData()
        {
            _accountantsSource.DataSource = _accountants;
            _customersSource.DataSource = _customers;
            _assignmentsSource.DataSource = _assignments;

            _accountantsGrid.DataSource = _accountantsSource;
            _customersGrid.DataSource = _customersSource;
            _assignmentsGrid.DataSource = _assignmentsSource;

            _accountantSelector.DataSource = _accountants.ToList();
            _accountantSelector.DisplayMember = nameof(Accountant.Name);
            _accountantSelector.ValueMember = nameof(Accountant.Id);

            _customerSelector.DataSource = _customers.ToList();
            _customerSelector.DisplayMember = nameof(CustomerWorkload.CompanyName);
            _customerSelector.ValueMember = nameof(CustomerWorkload.Id);
        }

        // ===== ÜGYFÉL HOZZÁRENDELÉSE KÖNYVELÕHÖZ =====
        private void SaveAssignment()
        {
            if (_accountantSelector.SelectedItem is not Accountant accountant ||
                _customerSelector.SelectedItem is not CustomerWorkload customer)
            {
                MessageBox.Show(
                    "Válassz könyvelõt és ügyfelet.",
                    "Hiányzó adat",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                return;
            }

            var existing = _assignments.FirstOrDefault(x => x.CustomerId == customer.Id);

            if (existing is not null)
            {
                existing.AccountantId = accountant.Id;
                existing.AccountantName = accountant.Name;
                existing.AssignedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm");
            }
            else
            {
                _assignments.Add(new AssignmentRow
                {
                    AccountantId = accountant.Id,
                    AccountantName = accountant.Name,
                    CustomerId = customer.Id,
                    CustomerName = customer.CompanyName,
                    EstimatedHours = customer.EstimatedHours,
                    AssignedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm")
                });
            }

            customer.AssignedAccountantName = accountant.Name;

            RecalculateAssignments();
        }

        // ===== KAPACITÁS ÚJRASZÁMÍTÁS =====
        private void RecalculateAssignments()
        {
            foreach (var accountant in _accountants)
            {
                accountant.AssignedHours = _assignments
                    .Where(x => x.AccountantId == accountant.Id)
                    .Sum(x => x.EstimatedHours);
            }

            _accountantsSource.ResetBindings(false);
            _customersSource.ResetBindings(false);
            _assignmentsSource.ResetBindings(false);

            RefreshSummary();
        }

        // ===== FEJLÉC ÖSSZESÍTÕ FRISSÍTÉSE =====
        private void RefreshSummary()
        {
            var totalCapacity = _accountants.Sum(x => x.MonthlyCapacityHours);
            var totalAssigned = _accountants.Sum(x => x.AssignedHours);
            var remaining = totalCapacity - totalAssigned;

            _summaryLabel.Text = $"Összkapacitás: {totalCapacity} óra | Kiosztott: {totalAssigned} óra | Szabad: {remaining} óra";
        }

        // ===== ÚJ TESZT KÖNYVELÕ HOZZÁADÁSA =====
        private void AddMockAccountant()
        {
            var newId = _accountants.Count == 0 ? 1 : _accountants.Max(x => x.Id) + 1;

            _accountants.Add(new Accountant
            {
                Id = newId,
                Name = $"Új könyvelõ {newId}",
                Email = $"konyvelo{newId}@contopro.hu",
                MonthlyCapacityHours = 160
            });

            BindData();
            RefreshSummary();
            RecalculateAssignments();
        }
    }

    // ===== MODELL: KÖNYVELÕ =====
    public sealed class Accountant
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public int MonthlyCapacityHours { get; set; }
        public int AssignedHours { get; set; }
        public int RemainingHours => MonthlyCapacityHours - AssignedHours;
    }

    // ===== MODELL: ÜGYFÉL TERHELÉS =====
    public sealed class CustomerWorkload
    {
        public int Id { get; set; }
        public string CompanyName { get; set; } = string.Empty;
        public string ServiceName { get; set; } = string.Empty;
        public int EstimatedHours { get; set; }
        public string AssignedAccountantName { get; set; } = string.Empty;
    }

    // ===== MODELL: HOZZÁRENDELÉS =====
    public sealed class AssignmentRow
    {
        public int AccountantId { get; set; }
        public string AccountantName { get; set; } = string.Empty;
        public int CustomerId { get; set; }
        public string CustomerName { get; set; } = string.Empty;
        public int EstimatedHours { get; set; }
        public string AssignedAt { get; set; } = string.Empty;
    }
}