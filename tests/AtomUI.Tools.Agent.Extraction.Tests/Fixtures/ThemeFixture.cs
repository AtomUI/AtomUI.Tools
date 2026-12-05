namespace AtomUI.Tools.Agent.Extraction.Tests.Fixtures;

internal static class ThemeFixture
{
    public const string AvaloniaUri = "https://github.com/avaloniaui";

    public const string Exports = """
        [assembly: AtomUI.Tools.Agent.LLMsExport(typeof(Fixture.First), AtomUI.Tools.Agent.LLMsCategory.General)]
        """;

    public const string Mappings = """
        [assembly: System.Reflection.AssemblyMetadata("AtomUIAgent.Theme.ContractVersion", "1")]
        [assembly: System.Reflection.AssemblyMetadata("AtomUIAgent.Theme.SemanticPartAttribute", "Fixture.Theme.PartAttribute")]
        [assembly: System.Reflection.AssemblyMetadata("AtomUIAgent.Theme.ControlTokenAttribute", "Fixture.Theme.ControlTokensAttribute")]
        [assembly: System.Reflection.AssemblyMetadata("AtomUIAgent.Theme.GlobalTokenAttribute", "Fixture.Theme.SharedTokensAttribute")]
        [assembly: System.Reflection.AssemblyMetadata("AtomUIAgent.Theme.TokenLayerAttribute", "Fixture.Theme.TokenLayerAttribute")]
        [assembly: System.Reflection.AssemblyMetadata("AtomUIAgent.Theme.TokenRootType", "Fixture.Theme.TokenRoot")]
        [assembly: System.Reflection.AssemblyMetadata("AtomUIAgent.Theme.TokenResourceExtension", "Fixture.Theme.TokenReference`1")]
        [assembly: System.Reflection.AssemblyMetadata("AtomUIAgent.Theme.GlobalTokenKindType", "Fixture.Theme.SharedKind")]
        """;

    public const string Provider = """
        using System;
        using Avalonia.Markup.Xaml;

        namespace Fixture.Theme;

        public enum Occurrence { Single, Optional, Multiple }
        public enum EntryStyle { Root, Selector, SelectorAndTheme }
        public enum Layer { Seed, Map, Alias }
        public enum SharedKind { Primary, Secondary, Detail }

        [AttributeUsage(AttributeTargets.Class, AllowMultiple = true)]
        public sealed class PartAttribute : Attribute
        {
            public PartAttribute() { }
            public PartAttribute(string name) => Name = name;
            public string? Name { get; set; }
            public Type? ContractType { get; set; }
            public Occurrence Cardinality { get; set; }
            public EntryStyle Customization { get; set; }
            public string? SelectorClass { get; set; }
            public bool CrossVisualRoot { get; set; }
            public bool RuntimeCreated { get; set; }
            public string? Since { get; set; }
        }

        [AttributeUsage(AttributeTargets.Class)]
        public sealed class ControlTokensAttribute : Attribute;
        [AttributeUsage(AttributeTargets.Class)]
        public sealed class SharedTokensAttribute : Attribute;
        [AttributeUsage(AttributeTargets.Property)]
        public sealed class TokenLayerAttribute(Layer layer) : Attribute
        {
            public Layer Layer { get; } = layer;
        }

        public abstract class TokenReference<T> : MarkupExtension where T : struct, Enum
        {
            public T Kind { get; set; }
            public override object ProvideValue(IServiceProvider serviceProvider) => throw new NotSupportedException();
        }

        public class TokenRoot
        {
            public int RootOnly { get; set; }
        }

        public static class Snapshots
        {
            public static string Export(System.Collections.Generic.IReadOnlyList<System.Reflection.Assembly> assemblies)
                => throw new InvalidOperationException("Must never be called by extraction.");
        }
        """;

    public const string Controls = """
        using Avalonia;
        using Avalonia.Controls;
        using Fixture.Theme;

        namespace Fixture;

        /// <summary>A themed fixture control.</summary>
        [Part("icon", ContractType = typeof(Border), Cardinality = Occurrence.Optional,
            Customization = EntryStyle.SelectorAndTheme, SelectorClass = "semantic-icon",
            CrossVisualRoot = true, RuntimeCreated = true, Since = "2.0.0")]
        [Part(Name = "body.content")]
        public class First : ContentControl
        {
            /// <summary>An accent size.</summary>
            public static readonly StyledProperty<int> AccentProperty = AvaloniaProperty.Register<First, int>(nameof(Accent), 1);
            /// <summary>An accent size.</summary>
            public int Accent { get => GetValue(AccentProperty); set => SetValue(AccentProperty, value); }
        }

        public class TokensBase : TokenRoot
        {
            /// <summary>An inherited token.</summary>
            public int Inherited { get; set; }
            public string? Spacing { get; set; }
        }

        [ControlTokens]
        public class FirstToken : TokensBase
        {
            /// <summary>The nearest spacing token.</summary>
            public new int Spacing { get; set; }
            public static int Static { get; set; }
            internal int Internal { get; set; }
        }

        [ControlTokens]
        public class DetachedToken : TokenRoot
        {
            public int Orphan { get; set; }
        }

        [SharedTokens]
        public class SharedTokens : TokenRoot
        {
            [TokenLayer(Layer.Seed)] public int Primary { get; set; }
            [TokenLayer(Layer.Map)] public int Secondary { get; set; }
            [TokenLayer(Layer.Alias)] public int Detail { get; set; }
            public int Ordinary { get; set; }
        }

        [Part("unexported")]
        public class Other : ContentControl;
        """;

    public const string Generated = """
        [assembly: Avalonia.Metadata.XmlnsDefinition("urn:fixture-theme", "Fixture.Generated")]
        namespace Fixture.Generated;
        public sealed class FirstIconStyle : Avalonia.Styling.Style;
        internal sealed class FirstBodyContentStyle : Avalonia.Styling.Style;
        public enum Choices { Spacing, Inherited, Primary }
        public sealed class FirstTokenResourceExtension : Fixture.Theme.TokenReference<Choices>;
        public enum DetachedChoices { Orphan }
        public sealed class DetachedTokenResourceExtension : Fixture.Theme.TokenReference<DetachedChoices>;
        public sealed class SharedResourceExtension : Fixture.Theme.TokenReference<Fixture.Theme.SharedKind>;
        """;

    public const string Theme = """
        <ControlTheme xmlns="https://github.com/avaloniaui"
                      xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
                      xmlns:f="using:Fixture" xmlns:g="urn:fixture-theme"
                      x:Key="{x:Type f:First}" TargetType="f:First">
          <Setter Property="Accent" Value="4"/>
          <Setter Property="f:First.Accent" Value="{g:SharedResource Primary}"/>
          <Style Selector="^[Accent=7]"><Setter Property="Accent" Value="{g:FirstTokenResource Spacing}"/></Style>
          <Style Selector="^:pointerover"><Setter Property="Accent" Value="11"/></Style>
          <Style Selector="^ /template/ Border"><Setter Property="Accent" Value="99"/></Style>
          <Setter Property="Template">
            <ControlTemplate>
              <Border x:Name="PART_Frame"><ContentPresenter Name="PART_Inner"/></Border>
            </ControlTemplate>
          </Setter>
        </ControlTheme>
        """;
}
