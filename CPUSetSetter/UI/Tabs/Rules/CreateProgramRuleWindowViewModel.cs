using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CPUSetSetter.Config.Models;
using CPUSetSetter.Util;
using Microsoft.Win32;
using System.Diagnostics;
using System.Windows;


namespace CPUSetSetter.UI.Tabs.Rules
{
    public partial class CreateProgramRuleWindowViewModel : ObservableObject
    {
        private readonly Action CloseWindow;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(CanCreate))]
        private string _rulePath = string.Empty;

        [ObservableProperty]
        private LogicalProcessorMask _selectedMask = LogicalProcessorMask.NoMask;

        [ObservableProperty]
        private ProcessPriorityClass? _selectedPriorityClass;

        private ProcessPriorityClass? _previouslySelectedPriorityClass;

        public bool CanCreate => RulePath.Length > 0 && !AppConfig.Instance.ProgramRules.Any(existingRule => RuleHelpers.PathsEqual(existingRule.ProgramPath, RulePath));

        [RelayCommand]
        private void OpenBrowseDialog()
        {
            OpenFileDialog dialog = new();
            dialog.Filter = "All Files (*.*)|*.*";

            bool? result = dialog.ShowDialog();
            if (result == true)
            {
                RulePath = dialog.FileName;
            }
        }

        [RelayCommand]
        private void CreateProgramRule()
        {
            // Create, add and apply the new ProgramRule
            ProgramRule programRule = new(RulePath, SelectedMask, false, false, SelectedPriorityClass);
            AppConfig.Instance.ProgramRules.Add(programRule);
            programRule.SetMask(SelectedMask, false);
            CloseWindow();
        }

        public CreateProgramRuleWindowViewModel(Action closeWindow)
        {
            CloseWindow = closeWindow;
        }

        partial void OnSelectedPriorityClassChanged(ProcessPriorityClass? value)
        {
            if (value == ProcessPriorityClass.High)
            {
                MessageBoxResult result = MessageBox.Show(
                    "High priority can starve critical system processes and make the program unresponsive to other applications.\n\nApply High priority anyway?",
                    "Priority warning",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Warning);
                if (result != MessageBoxResult.Yes)
                {
                    _selectedPriorityClass = _previouslySelectedPriorityClass;
                    OnPropertyChanged(nameof(SelectedPriorityClass));
                    return;
                }
            }
            _previouslySelectedPriorityClass = value;
        }
    }
}
