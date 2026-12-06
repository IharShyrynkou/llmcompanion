using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace LLMCompanion.Models;

/// <summary>One chat line. Content notifies so streaming updates the UI live.</summary>
public class ChatMessage : INotifyPropertyChanged
{
    public string Role { get; set; } = "user"; // user | assistant | system

    private string _content = "";
    public string Content
    {
        get => _content;
        set { _content = value; OnPropertyChanged(); }
    }

    public string DisplayName => Role switch
    {
        "user" => "Вы",
        "assistant" => "LLM",
        _ => "Система"
    };

    public static ChatMessage User(string c) => new() { Role = "user", Content = c };
    public static ChatMessage Assistant(string c) => new() { Role = "assistant", Content = c };
    public static ChatMessage System(string c) => new() { Role = "system", Content = c };

    public event PropertyChangedEventHandler? PropertyChanged;
    void OnPropertyChanged([CallerMemberName] string? n = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(n));
}