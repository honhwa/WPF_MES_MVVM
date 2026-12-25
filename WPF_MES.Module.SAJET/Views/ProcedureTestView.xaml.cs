using System.Windows.Controls;
using System.Windows.Input;
using WPF_MES.Module.SAJET.ViewModels;

namespace WPF_MES.Module.SAJET.Views;

/// <summary>
/// 存储过程测试页面。
/// </summary>
public partial class ProcedureTestView : UserControl
{
    public ProcedureTestView()
    {
        InitializeComponent();
        DataContext = new ProcedureTestViewModel();
    }

    private void ProcedureName_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        e.Handled = true;

        if (DataContext is ProcedureTestViewModel vm &&
            vm.LoadParametersCommand.CanExecute(null))
        {
            vm.LoadParametersCommand.Execute(null);
        }
    }
}
