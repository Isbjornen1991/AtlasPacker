using System.Windows;

namespace AtlasPacker;

public partial class OptionsWindow : Window
{
    public OptionsWindow(int maximumUndoSteps)
    {
        if (maximumUndoSteps is < 1 or > 500)
        {
            throw new ArgumentOutOfRangeException(nameof(maximumUndoSteps));
        }

        InitializeComponent();
        UndoStepsSlider.Value = maximumUndoSteps;
        UpdateUndoStepsLabel();
    }

    public int MaximumUndoSteps => (int)UndoStepsSlider.Value;

    private void UndoStepsSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (IsInitialized)
        {
            UpdateUndoStepsLabel();
        }
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = true;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
    }

    private void UpdateUndoStepsLabel()
    {
        UndoStepsLabel.Text = $"{UndoStepsSlider.Value:0} steps";
    }
}
