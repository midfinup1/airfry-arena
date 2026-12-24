namespace AirFryArena.Simulation;

internal static class OneDimensionalFemHeatSolver
{
    public static IReadOnlyList<double> CreateUniformProfile(int elementCount, double temperatureC)
    {
        if (elementCount < 2)
        {
            throw new ArgumentOutOfRangeException(
                nameof(elementCount),
                "Число конечных элементов должно быть не меньше 2.");
        }

        if (!double.IsFinite(temperatureC))
        {
            throw new ArgumentOutOfRangeException(
                nameof(temperatureC),
                "Температура должна быть конечным числом.");
        }

        var nodes = new double[elementCount + 1];
        Array.Fill(nodes, temperatureC);
        return Array.AsReadOnly(nodes);
    }

    public static double CalculateAverageTemperature(IReadOnlyList<double> temperatureNodesC)
    {
        ArgumentNullException.ThrowIfNull(temperatureNodesC);

        if (temperatureNodesC.Count < 2)
        {
            throw new ArgumentException(
                "Профиль температуры должен содержать не менее двух узлов.",
                nameof(temperatureNodesC));
        }

        // Точный интеграл кусочно-линейного решения МКЭ по [0, L], делённый на L (формула трапеций)
        var elementCount = temperatureNodesC.Count - 1;
        var sum = 0.5 * (temperatureNodesC[0] + temperatureNodesC[^1]);

        for (var i = 1; i < elementCount; i++)
        {
            sum += temperatureNodesC[i];
        }

        return sum / elementCount;
    }

    public static IReadOnlyList<double> AdvanceStep(
        IReadOnlyList<double> currentNodesC,
        double domainLengthMeters,
        double volumetricHeatCapacityJPerM3K,
        double thermalConductivityWPerMK,
        double deltaSeconds,
        double leftBetaWPerM2K,
        double leftExternalTemperatureC,
        double rightBetaWPerM2K,
        double rightExternalTemperatureC)
    {
        ArgumentNullException.ThrowIfNull(currentNodesC);

        if (currentNodesC.Count < 3)
        {
            throw new ArgumentException(
                "Сетка 1D-МКЭ должна содержать не менее 3 узлов.",
                nameof(currentNodesC));
        }

        for (var i = 0; i < currentNodesC.Count; i++)
        {
            if (!double.IsFinite(currentNodesC[i]))
            {
                throw new ArgumentOutOfRangeException(
                    nameof(currentNodesC),
                    "Температуры во всех узлах сетки должны быть конечными числами.");
            }
        }

        if (!double.IsFinite(deltaSeconds) || deltaSeconds < 0.0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(deltaSeconds),
                "Шаг времени должен быть конечным и неотрицательным.");
        }

        if (deltaSeconds == 0.0)
        {
            return currentNodesC;
        }

        var n = currentNodesC.Count;
        var elementCount = n - 1;
        var h = domainLengthMeters / elementCount;

        // Сборка трёхдиагональной СЛАУ: (M / dt + G + A_beta) * T^{n+1} = (M / dt) * T^n + b_beta
        var lower = new double[n];
        var diag = new double[n];
        var upper = new double[n];
        var rhs = new double[n];

        var elementMass = 0.5 * volumetricHeatCapacityJPerM3K * h / deltaSeconds;
        var elementStiffness = thermalConductivityWPerMK / h;

        for (var e = 0; e < elementCount; e++)
        {
            diag[e] += elementMass + elementStiffness;
            diag[e + 1] += elementMass + elementStiffness;
            upper[e] -= elementStiffness;
            lower[e + 1] -= elementStiffness;

            rhs[e] += elementMass * currentNodesC[e];
            rhs[e + 1] += elementMass * currentNodesC[e + 1];
        }

        // Учёт 3-го краевого условия на границах x = 0 и x = L
        if (leftBetaWPerM2K > 0.0)
        {
            diag[0] += leftBetaWPerM2K;
            rhs[0] += leftBetaWPerM2K * leftExternalTemperatureC;
        }

        if (rightBetaWPerM2K > 0.0)
        {
            diag[n - 1] += rightBetaWPerM2K;
            rhs[n - 1] += rightBetaWPerM2K * rightExternalTemperatureC;
        }

        var nextNodes = SolveTridiagonal(lower, diag, upper, rhs);
        return Array.AsReadOnly(nextNodes);
    }

    private static double[] SolveTridiagonal(
        double[] lower,
        double[] diag,
        double[] upper,
        double[] rhs)
    {
        var n = diag.Length;
        var cPrime = new double[n];
        var dPrime = new double[n];

        cPrime[0] = upper[0] / diag[0];
        dPrime[0] = rhs[0] / diag[0];

        for (var i = 1; i < n; i++)
        {
            var denominator = diag[i] - lower[i] * cPrime[i - 1];
            if (i < n - 1)
            {
                cPrime[i] = upper[i] / denominator;
            }

            dPrime[i] = (rhs[i] - lower[i] * dPrime[i - 1]) / denominator;
        }

        var solution = new double[n];
        solution[n - 1] = dPrime[n - 1];

        for (var i = n - 2; i >= 0; i--)
        {
            solution[i] = dPrime[i] - cPrime[i] * solution[i + 1];
        }

        return solution;
    }
}