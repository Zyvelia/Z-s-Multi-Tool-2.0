using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace ZModuleSdk;

// Optional UI helpers. No module activation, data access or background work.
public static class WorkspaceControls
{
    public static Button ActionMenu(string label, Action<Action> invoke, params (string Label, Action Run)[] actions)
    {
        var button = ModuleDesign.Use(new Button { Content = label + " ▾", Margin = new Thickness(3), Padding = new Thickness(10,6,10,6) }, ModuleDesign.ButtonStyle);
        var menu = new ContextMenu { MaxHeight = 440 };
        menu.SetResourceReference(FrameworkElement.StyleProperty, "Z.ModuleActions.Menu");
        foreach (var (text, run) in actions)
        {
            var item = new MenuItem { Header = text };
            item.SetResourceReference(FrameworkElement.StyleProperty, "Z.ModuleActions.Item");
            item.Click += (_, _) => invoke(run);
            menu.Items.Add(item);
        }
        button.ContextMenu = menu;
        button.Click += (_, _) => { menu.PlacementTarget = button; menu.Placement = PlacementMode.Bottom; menu.IsOpen = true; };
        return button;
    }

    // Factory runs only when requested on the UI dispatcher. Caller supplies error handling.
    // Keep expensive I/O out of the factory; use the existing module task services for work.
    public static Expander DeferredPanel(string label, Func<UIElement> create, Action<Exception> onError)
    {
        var panel = new Expander { Header = label, IsExpanded = false };
        panel.SetResourceReference(Control.ForegroundProperty, ModuleTheme.Text);
        bool building = false;
        panel.Expanded += (_, e) =>
        {
            if (!ReferenceEquals(e.Source, panel) || panel.Content != null || building) return;
            building = true;
            try { panel.Content = create(); }
            catch (Exception ex) { panel.IsExpanded = false; onError(ex); }
            finally { building = false; }
        };
        return panel;
    }
}

// Optional interface, local UI only. No reflection, arbitrary commands, or remote entry point.
// New modules using this interface must declare the appropriate minimum host version.
public interface IWorkspaceToolModule
{
    bool TryRunWorkspaceTool(string toolId);
}
