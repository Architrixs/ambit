using FluentAssertions;

namespace Ambit.Core.Tests;

public sealed class AmbitConfigurationTests
{
    [Fact]
    public void NewConfiguration_HasBuiltInTypesAndDefaultStyle()
    {
        var config = new AmbitConfiguration();

        config.Registry.GetRegionFactory("rectangle").Should().NotBeNull();
        config.DefaultRegionStyle.Should().BeSameAs(RegionStyle.Default);
    }

    [Fact]
    public void Configurations_OwnIsolatedRegistries()
    {
        var a = new AmbitConfiguration().RegisterRegionType(new StubRegionFactory("custom"));
        var b = new AmbitConfiguration();

        a.Registry.GetRegionFactory("custom").Should().NotBeNull();
        var lookup = () => b.Registry.GetRegionFactory("custom");
        lookup.Should().Throw<KeyNotFoundException>();
        a.Registry.Should().NotBeSameAs(b.Registry);
    }

    [Fact]
    public void ConfigureDefaultStyle_ReplacesStyleWithoutMutatingSharedDefault()
    {
        var config = new AmbitConfiguration().ConfigureDefaultStyle(s => s.With(strokeColorHex: "#FF0000"));

        config.DefaultRegionStyle.StrokeColorHex.Should().Be("#FF0000");
        RegionStyle.Default.StrokeColorHex.Should().Be("#38BDF8");
    }

    [Fact]
    public void TryRegister_ReturnsFalseOnDuplicate()
    {
        var registry = new AmbitConfiguration().Registry;

        registry.TryRegister(new StubRegionFactory("x")).Should().BeTrue();
        registry.TryRegister(new StubRegionFactory("x")).Should().BeFalse();
    }

    private sealed class StubRegionFactory(string typeId) : IRegionFactory
    {
        public string TypeId { get; } = typeId;

        public IEditableRegion Create(RegionDto dto, IReadOnlyList<IDecoration> decorations) => throw new NotSupportedException();

        public RegionDto ToDto(IRegion region, IReadOnlyList<DecorationDto> decorations) => throw new NotSupportedException();
    }
}
