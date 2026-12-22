using OsSim.Domain.Simulation;

namespace OsSim.Wpf.ViewModels;

public interface ISimulationAreaViewModel
{
    SimulationArea Area { get; }

    string Title { get; }

    string Subtitle { get; }

    string VirtualClockLabel { get; }

    string ConfigurationStatusLabel { get; }
    string ConfigurationStatusColor { get; }
    string ConfigurationWarningText { get; }
    string AppliedConfigurationSummary { get; }
    string ConfigurationChangesSummary { get; }

    object ActivePlayback { get; }

    SimulationActionVisual CurrentAction { get; }

    IReadOnlyList<MetricCardVisual> MetricCards { get; }

    IReadOnlyList<PseudocodeLineVisual> PseudocodeSteps { get; }

    IReadOnlyList<SimulationEvent> Events { get; }

    QuizPromptVisual? CurrentQuiz { get; }

    void AnswerQuiz(string option);
}
