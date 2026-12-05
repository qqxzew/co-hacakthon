namespace Hacek.Engine.Tests;

/// <summary>Distribution sanity of the Marsaglia–Tsang Gamma and the Beta built from two Gammas.</summary>
public sealed class SamplerTests
{
    private const int N = 40_000;

    [Theory]
    [InlineData(1.0, 1.0)]
    [InlineData(2.0, 1.5)]
    [InlineData(1.5, 1.5)]
    [InlineData(3.0, 7.0)]
    [InlineData(20.0, 5.0)]
    [InlineData(0.5, 0.5)]   // shape < 1 boost path
    [InlineData(0.3, 2.0)]
    public void Beta_has_the_right_mean_and_variance(double a, double b)
    {
        var rng = new SplitMixSource(42);
        var xs = new double[N];
        for (var i = 0; i < N; i++)
        {
            xs[i] = BetaThetaSampler.Beta(a, b, rng);
            Assert.InRange(xs[i], 0.0, 1.0);
        }

        var mean = xs.Average();
        var variance = xs.Select(x => (x - mean) * (x - mean)).Sum() / (N - 1);
        var expectedMean = a / (a + b);
        var expectedVariance = a * b / ((a + b) * (a + b) * (a + b + 1));

        // Standard error of the mean is sqrt(var/N) ≤ 0.0025 here; allow ~4 SE.
        Assert.InRange(mean, expectedMean - 0.01, expectedMean + 0.01);
        Assert.InRange(variance, expectedVariance * 0.93, expectedVariance * 1.07);
    }

    [Theory]
    [InlineData(1.0)]
    [InlineData(2.5)]
    [InlineData(9.0)]
    [InlineData(0.4)]
    public void Gamma_has_mean_and_variance_equal_to_the_shape(double shape)
    {
        var rng = new SplitMixSource(7);
        var xs = Enumerable.Range(0, N).Select(_ => BetaThetaSampler.Gamma(shape, rng)).ToArray();
        Assert.All(xs, x => Assert.True(x >= 0 && double.IsFinite(x)));

        var mean = xs.Average();
        var variance = xs.Select(x => (x - mean) * (x - mean)).Sum() / (N - 1);
        Assert.InRange(mean, shape * 0.97, shape * 1.03);
        Assert.InRange(variance, shape * 0.92, shape * 1.08);
    }

    [Fact]
    public void Normal_is_standard()
    {
        var rng = new SplitMixSource(3);
        var xs = Enumerable.Range(0, N).Select(_ => BetaThetaSampler.Normal(rng)).ToArray();
        var mean = xs.Average();
        var variance = xs.Select(x => (x - mean) * (x - mean)).Sum() / (N - 1);
        Assert.InRange(mean, -0.02, 0.02);
        Assert.InRange(variance, 0.97, 1.03);
    }

    [Fact]
    public void Same_seed_gives_the_same_theta()
    {
        var sampler = new BetaThetaSampler(EngineConfig.Default);
        var arms = PlayerArms.Fresh(EngineConfig.Default);
        arms.Alpha[2] = 4;
        var cls = ClassStats.Neutral(EngineConfig.Default);

        var first = new double[EngineConstants.ArmCount];
        var second = new double[EngineConstants.ArmCount];
        var other = new double[EngineConstants.ArmCount];
        sampler.Sample(arms, cls, new SplitMixSource(99), first);
        sampler.Sample(arms, cls, new SplitMixSource(99), second);
        sampler.Sample(arms, cls, new SplitMixSource(100), other);

        Assert.Equal(first, second);
        Assert.NotEqual(first, other);
        Assert.All(first, t => Assert.InRange(t, 0.0, 1.0));
    }

    [Fact]
    public void Sample_applies_the_class_blend()
    {
        // Fresh arms (1/1) + class mean m = 0.9 on arm 0 and 0.1 on arm 1 → Beta(2.8, 1.2) vs Beta(1.2, 2.8).
        var sampler = new BetaThetaSampler(EngineConfig.Default);
        var arms = PlayerArms.Fresh(EngineConfig.Default);
        var cls = new ClassStats([0.9, 0.1, 0.5, 0.5, 0.5, 0.5], PlayerArms.Fresh(EngineConfig.Default), 10);
        var rng = new SplitMixSource(5);
        var sums = new double[EngineConstants.ArmCount];
        var theta = new double[EngineConstants.ArmCount];
        const int draws = 20_000;
        for (var i = 0; i < draws; i++)
        {
            sampler.Sample(arms, cls, rng, theta);
            for (var k = 0; k < theta.Length; k++)
                sums[k] += theta[k];
        }

        Assert.InRange(sums[0] / draws, 0.68, 0.72); // 2.8 / 4
        Assert.InRange(sums[1] / draws, 0.28, 0.32);
        Assert.InRange(sums[2] / draws, 0.48, 0.52);
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(-1.0)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void Invalid_shapes_degrade_instead_of_throwing(double shape)
    {
        var rng = new SplitMixSource(1);
        Assert.Equal(0.0, BetaThetaSampler.Gamma(shape, rng));
        Assert.Equal(0.5, BetaThetaSampler.Beta(shape, shape, rng));
    }

    [Fact]
    public void A_degenerate_uniform_source_cannot_hang_the_sampler()
    {
        var x = BetaThetaSampler.Beta(2, 3, new ConstantSource(0.999999));
        Assert.InRange(x, 0.0, 1.0);
    }

    [Fact]
    public void Wrong_output_length_throws()
    {
        var sampler = new BetaThetaSampler(EngineConfig.Default);
        Assert.Throws<ArgumentException>(() =>
            sampler.Sample(PlayerArms.Fresh(EngineConfig.Default), ClassStats.Neutral(EngineConfig.Default),
                new SplitMixSource(1), new double[3]));
    }

    private sealed class ConstantSource(double value) : IUniformSource
    {
        public double NextDouble() => value;
    }
}
