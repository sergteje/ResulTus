// Copyright (c) ResulTus. All rights reserved.

using System.Reflection;

namespace ResulTus.Mediator.Tests;

/// <summary>Compile-time composition of independently distributed mediator modules.</summary>
public class MediatorModuleTests
{
    private const string ModuleA = """
        using System.Threading;
        using System.Threading.Tasks;
        using ResulTus.Mediator;

        [assembly: MediatorModule(typeof(ModuleA.Marker))]
        namespace ModuleA;
        public sealed class Marker { }
        public sealed record Ping(int Value) : IRequest<int>;
        public sealed class PingHandler : IRequestHandler<Ping, int>
        {
            public ValueTask<int> Handle(Ping request, CancellationToken cancellationToken)
                => new(request.Value + 1);
        }

        public sealed class AddTen<TRequest> : IPipelineBehavior<TRequest, int>
            where TRequest : IRequest<int>
        {
            public async ValueTask<int> Handle(TRequest request, RequestHandlerDelegate<TRequest, int> next, CancellationToken cancellationToken)
                => 10 + await next(request, cancellationToken);
        }
        """;

    private const string ModuleB = """
        using System.Threading;
        using System.Threading.Tasks;
        using System.Collections.Generic;
        using ResulTus.Mediator;

        namespace ModuleB;
        public sealed class Marker { }
        public sealed record Pong(int Value) : IRequest<int>;

        [MediatorModule(typeof(Marker))]
        public sealed class PongHandler : IRequestHandler<Pong, int>
        {
            public static int Instances;
            public PongHandler() => Instances++;
            public ValueTask<int> Handle(Pong request, CancellationToken cancellationToken)
                => new(request.Value + 2);
        }

        [MediatorModule(typeof(Marker))]
        [HandlerDecorator]
        public sealed class DoubleResult<TRequest> : IHandlerDecorator<TRequest, int>
            where TRequest : IRequest<int>
        {
            public async ValueTask<int> Handle(TRequest request, RequestHandlerDelegate<TRequest, int> next, CancellationToken cancellationToken)
                => 2 * await next(request, cancellationToken);
        }

        public sealed record Notice : INotification;
        [MediatorModule(typeof(Marker))]
        public sealed class NoticeHandler : INotificationHandler<Notice>
        {
            public ValueTask Handle(Notice notification, CancellationToken cancellationToken) => default;
        }

        public sealed record Count : IStreamRequest<int>;
        [MediatorModule(typeof(Marker))]
        public sealed class CountHandler : IStreamRequestHandler<Count, int>
        {
            public IAsyncEnumerable<int> Handle(Count request, CancellationToken cancellationToken)
                => throw new System.NotImplementedException();
        }
        """;

    /// <summary>Given independent module libraries, selecting one registers and constructs only its components.</summary>
    [Fact]
    public async Task Inclusion_ShouldRegisterAndConstructOnlySelectedModules()
    {
        const string app = """
            using ResulTus.Mediator;
            [assembly: MediatorModuleSelection(typeof(ModuleA.Marker))]
            """;
        var aImage = MediatorHarness.EmitLibrary("SelectedMediatorModuleA", ModuleA);
        var bImage = MediatorHarness.EmitLibrary("UnselectedMediatorModuleB", ModuleB);
        var a = MediatorHarness.LoadDynamic("SelectedMediatorModuleA", aImage);
        var b = MediatorHarness.LoadDynamic("UnselectedMediatorModuleB", bImage);
        var run = MediatorHarness.Run(app, ("SelectedMediatorModuleA", aImage), ("UnselectedMediatorModuleB", bImage));

        var assembly = run.Emit();
        run.Diagnostics.Should().BeEmpty();
        run.Text.Should().Contain("ModuleA.PingHandler").And.Contain("ModuleA.AddTen");
        run.Text.Should().NotContain("ModuleB.PongHandler").And.NotContain("ModuleB.DoubleResult")
            .And.NotContain("ModuleB.NoticeHandler").And.NotContain("ModuleB.CountHandler");

        var services = new ServiceCollection();
        var extension = assembly.GetType(
            "Microsoft.Extensions.DependencyInjection.ResulTusMediatorServiceCollectionExtensions", throwOnError: true)!;
        extension.GetMethod("AddResulTusMediator", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)!
            .Invoke(null, [services, ServiceLifetime.Scoped]);
        var excludedHandler = b.GetType("ModuleB.PongHandler", throwOnError: true)!;
        services.Should().NotContain(service => service.ServiceType == excludedHandler);
        using var provider = services.BuildServiceProvider(validateScopes: true);
        using var scope = provider.CreateScope();
        var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();
        var request = (IRequest<int>)Activator.CreateInstance(a.GetType("ModuleA.Ping", throwOnError: true)!, 31)!;
        (await mediator.Send(request, TestContext.Current.CancellationToken)).Should().Be(42);
        excludedHandler.GetField("Instances")!.GetValue(null).Should().Be(0);
    }

    /// <summary>Given independent modules, default, allowlist and exclusion-only composition select the expected handlers.</summary>
    [Theory]
    [InlineData("", true, true)]
    [InlineData("[assembly: MediatorModuleSelection(typeof(ModuleA.Marker))]\n[assembly: MediatorModuleSelection(typeof(ModuleB.Marker))]", true, true)]
    [InlineData("[assembly: MediatorModuleSelection(typeof(ModuleA.Marker), false)]", false, true)]
    public void Composition_ShouldPreserveDefaultAndHonorSelection(string selection, bool includeA, bool includeB)
    {
        var a = MediatorHarness.EmitLibrary("CompositionModuleA", ModuleA);
        var b = MediatorHarness.EmitLibrary("CompositionModuleB", ModuleB);
        var run = MediatorHarness.Run("using ResulTus.Mediator;\n" + selection, ("CompositionModuleA", a), ("CompositionModuleB", b));
        run.ShouldCompile();
        run.Diagnostics.Should().BeEmpty();
        run.Text.Contains("ModuleA.PingHandler", StringComparison.Ordinal).Should().Be(includeA);
        run.Text.Contains("ModuleB.PongHandler", StringComparison.Ordinal).Should().Be(includeB);
        run.Text.Contains("ModuleB.NoticeHandler", StringComparison.Ordinal).Should().Be(includeB);
        run.Text.Contains("ModuleB.CountHandler", StringComparison.Ordinal).Should().Be(includeB);
    }

    private const string LocalModules = """
        using System.Threading;
        using System.Threading.Tasks;
        using ResulTus.Mediator;

        __SELECTION__

        public sealed class A { }
        public sealed class B { }
        public sealed class Empty { }
        public sealed record Ping : IRequest<int>;

        [MediatorModule(typeof(A))]
        public sealed class HandlerA : IRequestHandler<Ping, int>
        {
            public ValueTask<int> Handle(Ping request, CancellationToken cancellationToken) => new(1);
        }
        [MediatorModule(typeof(B))]
        public sealed class HandlerB : IRequestHandler<Ping, int>
        {
            public ValueTask<int> Handle(Ping request, CancellationToken cancellationToken) => new(2);
        }
        """;

    /// <summary>Given two alternative handlers, selecting one module avoids a false duplicate diagnostic.</summary>
    [Fact]
    public void Selection_ShouldFilterBeforeDuplicateDetection()
    {
        var source = LocalModules.Replace("__SELECTION__", "[assembly: MediatorModuleSelection(typeof(A))]", StringComparison.Ordinal);
        var run = MediatorHarness.Run(source);
        run.ShouldCompile();
        run.Diagnostics.Should().BeEmpty();
        run.Text.Should().Contain("HandlerA").And.NotContain("HandlerB");
    }

    /// <summary>Given two active alternative handlers, duplicate detection remains an error.</summary>
    [Fact]
    public void BothSelected_ShouldDiagnoseDuplicate()
    {
        var source = LocalModules.Replace("__SELECTION__",
            "[assembly: MediatorModuleSelection(typeof(A))]\n[assembly: MediatorModuleSelection(typeof(B))]",
            StringComparison.Ordinal);
        MediatorHarness.Run(source).Diagnostics.Should().ContainSingle(d => d.Id == "RESULTMED002");
    }

    /// <summary>Given an empty selected module, registration still works and intentionally excluded handlers are informational.</summary>
    [Fact]
    public void EmptyModule_ShouldEmitEmptyDispatcherAndDistinguishExcludedHandlers()
    {
        var source = LocalModules.Replace("__SELECTION__", "[assembly: MediatorModuleSelection(typeof(Empty))]", StringComparison.Ordinal);
        var run = MediatorHarness.Run(source);
        run.ShouldCompile();
        run.Diagnostics.Should().ContainSingle(d => d.Id == "RESULTMED005" && d.Severity == DiagnosticSeverity.Info);
        run.Diagnostics.Should().NotContain(d => d.Id == "RESULTMED001");
        run.Text.Should().Contain("AddResulTusMediator").And.NotContain("HandlerA").And.NotContain("HandlerB");
    }

    /// <summary>Given conflicting selections of the same marker, the generator reports an error.</summary>
    [Fact]
    public void ConflictingSelection_ShouldReportAnError()
    {
        var source = LocalModules.Replace("__SELECTION__",
            "[assembly: MediatorModuleSelection(typeof(A))]\n[assembly: MediatorModuleSelection(typeof(A), false)]",
            StringComparison.Ordinal);
        MediatorHarness.Run(source).Diagnostics.Should().ContainSingle(d => d.Id == "RESULTMED006" && d.Severity == DiagnosticSeverity.Error);
    }

    /// <summary>Given an active orphan request, the original missing handler error remains.</summary>
    [Fact]
    public void SelectedModuleWithoutHandler_ShouldPreserveMissingHandlerDiagnostic()
    {
        const string source = """
            using ResulTus.Mediator;
            [assembly: MediatorModuleSelection(typeof(A))]
            public sealed class A { }
            [MediatorModule(typeof(A))]
            public sealed record Ping : IRequest<int>;
            """;
        MediatorHarness.Run(source).Diagnostics.Should().ContainSingle(d => d.Id == "RESULTMED001");
    }

    /// <summary>Valid attribute metadata is exposed unchanged, and null markers are rejected.</summary>
    [Fact]
    public void RuntimeAttributes_ShouldExposeMarkerAndSelection()
    {
        var module = new MediatorModuleAttribute(typeof(string));
        module.Marker.Should().Be(typeof(string));
        var included = new MediatorModuleSelectionAttribute(typeof(string));
        included.Marker.Should().Be(typeof(string));
        included.Include.Should().BeTrue();
        new MediatorModuleSelectionAttribute(typeof(int), include: false).Include.Should().BeFalse();
        Action invalidModule = () => _ = new MediatorModuleAttribute(null!);
        Action invalidSelection = () => _ = new MediatorModuleSelectionAttribute(null!);
        invalidModule.Should().Throw<ArgumentNullException>();
        invalidSelection.Should().Throw<ArgumentNullException>();
    }

    /// <summary>Invalid selection markers fail instead of silently selecting all modules.</summary>
    [Theory]
    [InlineData("null")]
    [InlineData("typeof(int[])")]
    [InlineData("typeof(System.Collections.Generic.List<>)")]
    public void InvalidSelectionMarker_ShouldReportInvalidModule(string marker)
    {
        var source = "using ResulTus.Mediator;\n[assembly: MediatorModuleSelection(" + marker + ")]";
        MediatorHarness.Run(source).Diagnostics.Should().ContainSingle(d => d.Id == "RESULTMED006");
    }

    /// <summary>Invalid membership on an otherwise valid component is diagnosed in an opted-in root.</summary>
    [Fact]
    public void InvalidMembershipMarker_ShouldReportInvalidModule()
    {
        var source = LocalModules.Replace("__SELECTION__", "[assembly: MediatorModuleSelection(typeof(A))]", StringComparison.Ordinal)
            .Replace("MediatorModule(typeof(B))", "MediatorModule(typeof(int[]))", StringComparison.Ordinal);
        MediatorHarness.Run(source).Diagnostics.Should().ContainSingle(d => d.Id == "RESULTMED006");
    }

    /// <summary>Deliberately excluded streaming handlers do not look like missing handlers.</summary>
    [Fact]
    public void ExcludedStreamHandler_ShouldReportInformationalDiagnostic()
    {
        const string source = """
            using System.Threading;
            using System.Collections.Generic;
            using ResulTus.Mediator;

            [assembly: MediatorModuleSelection(typeof(A), false)]
            public sealed class A { }
            public sealed record Count : IStreamRequest<int>;
            [MediatorModule(typeof(A))]
            public sealed class CountHandler : IStreamRequestHandler<Count, int>
            {
                public IAsyncEnumerable<int> Handle(Count request, CancellationToken cancellationToken)
                    => throw new System.NotImplementedException();
            }
            """;
        var run = MediatorHarness.Run(source);
        run.ShouldCompile();
        run.Diagnostics.Should().ContainSingle(d => d.Id == "RESULTMED005");
        run.Diagnostics.Should().NotContain(d => d.Id == "RESULTMED004");
    }

    /// <summary>Given a type-level marker and assembly default, the type-level marker wins.</summary>
    [Fact]
    public void TypeMarker_ShouldOverrideAssemblyMarker()
    {
        var source = LocalModules.Replace("__SELECTION__",
            "[assembly: MediatorModule(typeof(B))]\n[assembly: MediatorModuleSelection(typeof(A))]",
            StringComparison.Ordinal);
        var run = MediatorHarness.Run(source);
        run.ShouldCompile();
        run.Diagnostics.Should().BeEmpty();
        run.Text.Should().Contain("HandlerA").And.NotContain("HandlerB");
    }
}
