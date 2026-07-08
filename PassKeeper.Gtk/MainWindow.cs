using Gtk;
using LiteDB;
using PassKeeper.Gtk.Dialogs;
using PassKeeper.Gtk.Extensions;
using PassKeeper.Gtk.Interfaces.Services;
using PassKeeper.Gtk.Services;

namespace PassKeeper.Gtk;

public class MainWindow : Window
{
    private TreeView? _treeView;
    private ListStore? _listStore;
    private IDataStore? _dataStore;

    private readonly string _defaultTitle;

    private string? _textFilter;
    private bool _filterDeletedItems;
    
    public MainWindow(string title) : base(title)
    {
        _defaultTitle = title;
        
        SetDefaultSize(1200, 600);
        SetPosition(WindowPosition.Center);

        DeleteEvent += OnWindowDeleteEvent;
        Destroyed += OnWindowDestroyed;
        Shown += OnWindowShown;

        var vbox = new Box(Orientation.Vertical, 2);

        var menuBar = CreateWindowMenuBar();

        vbox.PackStart(menuBar, false, false, 0);

        // Filter input (place above the TreeView)
        var filterEntry = new Entry { PlaceholderText = "Type filter and press Enter" };
        filterEntry.ActivatesDefault = true;
        filterEntry.MarginTop = 1;
        filterEntry.MarginBottom = 1;
        filterEntry.MarginStart = 4;
        filterEntry.MarginEnd = 4;

        filterEntry.Activated += OnFilterEntryActivated;
        
        vbox.PackStart(filterEntry, false, false, 2);

        // TreeView setup
        _treeView = new TreeView();
        _listStore = new ListStore(
            typeof(string), // 0 ID
            typeof(string), // 1 Group
            typeof(string), // 2 Title
            typeof(string), // 3 Username
            typeof(string), // 4 Email
            typeof(string), // 5 Modified At
            typeof(string), // 6 Delete in 
            typeof(string)  // 7 Row color (foreground)
        );
        
        _treeView.Model = _listStore;
        _treeView.AppendColumn(NewTextColumn("ID", 0));
        _treeView.AppendColumn(NewTextColumn("Group", 1));
        _treeView.AppendColumn(NewTextColumn("Title", 2));
        _treeView.AppendColumn(NewTextColumn("Username", 3));
        _treeView.AppendColumn(NewTextColumn("Email", 4));
        _treeView.AppendColumn(NewTextColumn("Modified At", 5));
        _treeView.AppendColumn(NewTextColumn("Delete in", 6));

        // I.A. sugeriu por conta do problema de não interceptar clique direito
        _treeView.AddEvents((int)Gdk.EventMask.ButtonPressMask);

        _treeView.ButtonPressEvent += OnTreeViewButtonPressEvent;

        ScrolledWindow scrolledWindow = new ScrolledWindow();
        scrolledWindow.Add(_treeView);
        vbox.PackStart(scrolledWindow, true, true, 0);

        // Buttons
        Box buttonBox = new Box(Orientation.Horizontal, 2);
        Button addButton = new Button("Add");
        Button editButton = new Button("Edit");
        Button deleteButton = new Button("Delete");
        buttonBox.PackStart(addButton, false, false, 2);
        buttonBox.PackStart(editButton, false, false, 2);
        buttonBox.PackStart(deleteButton, false, false, 2);
        vbox.PackStart(buttonBox, false, false, 2);

        Add(vbox);

        addButton.Clicked += OnAddButtonClicked;
        editButton.Clicked += OnEditButtonClicked;
        deleteButton.Clicked += OnDeleteButtonClicked;
    }

    private static TreeViewColumn NewTextColumn(string title, int index)
    {
        var renderer = new CellRendererText();
        var column = new TreeViewColumn { Title = title, Resizable = true, Sizing = TreeViewColumnSizing.Autosize };
        column.PackStart(renderer, true);
        column.AddAttribute(renderer, "text", index);

        column.AddAttribute(renderer, "cell-background", 7);

        return column;
    }

    private MenuBar CreateWindowMenuBar()
    {
        var menuBar = new MenuBar();

        var fileMenuItem = new MenuItem("File");
        var fileMenu = new Menu();
        var openDbConnectionItem = new MenuItem("Open/reopen DB connection");
        var changeDbPasswordItem = new MenuItem("Change DB password");
        var exitItem = new MenuItem("Exit");

        fileMenu.Append(openDbConnectionItem);
        fileMenu.Append(changeDbPasswordItem);
        fileMenu.Append(new SeparatorMenuItem());
        fileMenu.Append(exitItem);
        fileMenuItem.Submenu = fileMenu;
        menuBar.Append(fileMenuItem);

        var optionsMenuItem = new MenuItem("Options");
        var optionsMenu = new Menu();
        var filterDeletedItemsItem = new CheckMenuItem("Filter deleted items");

        optionsMenu.Append(filterDeletedItemsItem);
        optionsMenuItem.Submenu = optionsMenu;
        menuBar.Append(optionsMenuItem);

        openDbConnectionItem.Activated += OnOpenDbConnectionActivated; 
        changeDbPasswordItem.Activated += OnChangeDbPasswordActivated;
        exitItem.Activated += OnExitItemActivated;
        filterDeletedItemsItem.Activated += (_, _) =>
        {
            _filterDeletedItems = filterDeletedItemsItem.Active;
            GetItems();
        };

        return menuBar;
    }

    private void OnAddButtonClicked(object? o, EventArgs eventArgs)
    {
        var dialog = new ItemDialog(this, "Add Item");
        
        dialog.Response += (_, args) =>
        {
            if (args.ResponseId == ResponseType.Ok)
            {
                if (!dialog.Validate())
                {
                    args.RetVal = true;
                    return;
                }

                var item = dialog.UpdateItem();

                _dataStore?.Add(item);
                
                GetItems();
                SelectItemOnTreeView(item.Id.ToString());
            }

            dialog.Dispose();
        };
        
        dialog.ShowAll();
    }
    
    private void OnEditButtonClicked(object? o, EventArgs eventArgs)
    {
        if (_treeView is null || _listStore is null) return;
        
        if (_treeView.Selection.GetSelected(out TreeIter iter))
        {
            var idStr = (string)_listStore.GetValue(iter, 0);
            var id = Guid.Parse(idStr);
            var item = _dataStore?.GetById(id);
            
            if (item == null) return;
            
            var dialog = new ItemDialog(this, "Edit Item", item);
                
            dialog.Response += (_, args) =>
            {
                if (args.ResponseId == ResponseType.Ok)
                {
                    if (!dialog.Validate())
                    {
                        args.RetVal = true;
                        return;
                    }

                    // TODO: melhorar, nao deveria ser o Dialog o responsável por atualizar o item
                    dialog.UpdateItem();

                    _dataStore?.Update(item);
                    
                    GetItems();
                    SelectItemOnTreeView(idStr);
                }

                dialog.Dispose();
            };
                
            dialog.ShowAll();
        }
    }
    
    private void OnDeleteButtonClicked(object? o, EventArgs eventArgs)
    {
        if (_treeView is null || _listStore is null) return;
        
        if (_treeView.Selection.GetSelected(out TreeIter iter))
        {
            var confirmacao = GenericDialogs.ShowConfirmDialog(this, "Are you sure you want to delete the item?");
            if (!confirmacao) return;
            
            var idStr = (string)_listStore.GetValue(iter, 0);
            var id = Guid.Parse(idStr);
            _dataStore?.SoftDelete(id);
            
            GetItems();
            SelectItemOnTreeView(idStr);
        }
    }

    private readonly IClipboardService _clipboardService = new ClipboardService();

    private void OnTreeViewButtonPressEvent(object o, ButtonPressEventArgs args)
    {
        if (o is not TreeView treeView) return;
        
        if (args.Event.Button == 3) // Right mouse button
        {
            var menu = new Menu();

            var copyPasswordMenuItem = new MenuItem("Copy password");
            copyPasswordMenuItem.Activated += (_, _) =>
            {
                if (treeView.Selection.GetSelected(out TreeIter iter))
                {
                    if (_listStore is null || _dataStore is null) return;
                    
                    var idStr = (string)_listStore.GetValue(iter, 0);
                    var id = Guid.Parse(idStr);

                    var item = _dataStore.GetById(id);
                    if (item == null) return;
                    
                    if (string.IsNullOrEmpty(item.Password))
                        return;

                    // Use the centralized clipboard service
                    _clipboardService.SetGenericTextTemporary(item.Password, TimeSpan.FromSeconds(30));
                }
            };

            menu.Append(copyPasswordMenuItem);

            menu.ShowAll();
            menu.Popup();
        }
    }
    
    private void OnOpenDbConnectionActivated(object? sender, EventArgs args)
    {
        GetKeyAndOpenDbConnection();
    }
    
    private void OnChangeDbPasswordActivated(object? sender, EventArgs e)
    {
        if (_dataStore is null) return;

        var currentResponse = GenericDialogs.ShowInputDialog(this, "Enter the current key:", true);
        if (!currentResponse.Item1) return;

        if (!_dataStore.VerifyPassword(currentResponse.Item2))
        {
            GenericDialogs.ShowErrorDialog(this, "The current key is incorrect.");
            return;
        }

        var newResponse = GenericDialogs.ShowInputDialog(this, "Enter the new key:", true);
        if (!newResponse.Item1) return;

        var confirmResponse = GenericDialogs.ShowInputDialog(this, "Confirm the new key:", true);
        if (!confirmResponse.Item1) return;

        if (string.IsNullOrWhiteSpace(newResponse.Item2))
        {
            GenericDialogs.ShowErrorDialog(this, "The new key must not be empty.");
            return;
        }

        if (newResponse.Item2 != confirmResponse.Item2)
        {
            GenericDialogs.ShowErrorDialog(this, "The new key and its confirmation do not match.");
            return;
        }

        var value = newResponse.Item2;

        _dataStore.ChangeDbPassword(value);

        OpenNewDbConnection(value);
        GetItems();
    }

    private void OnExitItemActivated(object? o, EventArgs eventArgs)
    {
        if (GenericDialogs.ShowConfirmDialog(this, "Are you sure you want to exit?"))
        {
            Application.Quit();
        }
    }

    private void OnWindowDestroyed(object? o, EventArgs eventArgs)
    {
        _treeView?.Dispose();
        _listStore?.Dispose();
        _dataStore?.Dispose();
    }

    private static void OnWindowDeleteEvent(object o, DeleteEventArgs args)
    {
        Application.Quit();
    }

    private void OnWindowShown(object? sender, EventArgs e)
    {
        GetKeyAndOpenDbConnection();
    }

    private void GetKeyAndOpenDbConnection()
    {
        var keyResponse = GenericDialogs.ShowInputDialog(this, "Enter the key:", true);
        if (keyResponse.Item1)
        {
            string value = keyResponse.Item2;

            OpenNewDbConnection(value);
            
            GetItems();
        }
    }

    private void OpenNewDbConnection(string? password)
    {
        if (_dataStore != null)
        {
            _dataStore.Dispose();
            _dataStore = null;
        }

        try
        {
            _dataStore = new DataStore(password, IsDebug);
        }
        catch (Exception ex)
        {
            _dataStore?.Dispose();
            _dataStore = null;
            
            GenericDialogs.ShowErrorDialog(this, ex.Message);
        }

        Title = _dataStore is not null
            ? $"{_defaultTitle} - {_dataStore.FullDbPath}"
            : _defaultTitle;
    }

    private void OnFilterEntryActivated(object? o, EventArgs eventArgs)
    {
        if (o is not Entry filterEntry) return;
        
        _textFilter = string.IsNullOrWhiteSpace(filterEntry.Text) ? null : filterEntry.Text;
        
        GetItems();
    }

    private void GetItems()
    {
        if (_listStore is null) return;
        
        _listStore.Clear();
        
        if (_dataStore is null) return;
        
        _dataStore.HardDeleteOlds();

        var itens = _dataStore.Get(_textFilter, _filterDeletedItems);
        
        foreach (var item in itens)
        {
            var daysToHardDelete = item.SoftDeletedIn.HasValue
                ? (item.SoftDeletedIn.Value.Add(DataStore.TimeToHardDelete) - DateTime.Now).ToDiasHoras()
                : null;
            
            var rowColor = item.SoftDeletedIn.HasValue ? "#FFCDD2" : null;
            
            _listStore.AppendValues(
                item.Id.ToString(),
                item.Group,
                item.Title,
                item.Username,
                item.Email,
                item.ModifiedAt.ToString(),
                daysToHardDelete,
                rowColor);
        }
    }
    
    private void SelectItemOnTreeView(string id)
    {
        if (_listStore is null || _treeView is null) return;
        
        if (_listStore.GetIterFirst(out TreeIter it))
        {
            do
            {
                if ((string)_listStore.GetValue(it, 0) == id)
                {
                    _treeView.Selection.SelectIter(it);
                    
                    var path = _listStore.GetPath(it);
                    // Executa o scroll no loop idle para garantir que o TreeView já esteja pronto.
                    GLib.Idle.Add(() =>
                    {
                        // useAlign = true e rowAlign = 0.5f centraliza a linha na área visível
                        _treeView.ScrollToCell(path, null, true, 0.5f, 0);
                        return false; // executa apenas uma vez
                    });
                    
                    break;
                }
            } while (_listStore.IterNext(ref it));
        }
    }
    
    private static bool IsDebug
    {
        get
        {
#if DEBUG
            return true;
#else
        return false;
#endif
        }
    }
}
