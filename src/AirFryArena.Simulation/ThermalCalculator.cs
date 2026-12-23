namespace AirFryArena.Simulation;

public sealed class ThermalCalculator
{
    private readonly SimulationSettings _settings;

    public ThermalCalculator(SimulationSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        if (settings.FemElementCount < 2)
        {
            throw new ArgumentOutOfRangeException(
                nameof(settings),
                "Число конечных элементов должно быть не меньше 2.");
        }

        if (!double.IsFinite(settings.ThermalTimeScale) || settings.ThermalTimeScale <= 0.0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(settings),
                "Масштаб физического времени должен быть положительным.");
        }

        _settings = settings;
    }

    public int NodeCount => _settings.FemElementCount + 1;

    public IReadOnlyList<double> CreateInitialTemperatureProfile(ProductType type)
    {
        var profile = _settings.GetProductProfile(type);
        return CreateUniformTemperatureProfile(profile.InitialTemperatureC);
    }

    public IReadOnlyList<double> CreateUniformTemperatureProfile(double temperatureC)
    {
        if (!double.IsFinite(temperatureC))
        {
            throw new ArgumentOutOfRangeException(
                nameof(temperatureC),
                "Температура должна быть конечным числом.");
        }

        var nodes = new double[NodeCount];
        Array.Fill(nodes, temperatureC);
        return Array.AsReadOnly(nodes);
    }

    public double CalculateBasketFillRatio(int activeProductCount)
    {
        if (activeProductCount < 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(activeProductCount),
                "Количество продуктов в корзине не может быть отрицательным.");
        }

        if (_settings.BasketCapacity <= 0)
        {
            return 0.0;
        }

        return Math.Clamp(
            (double)activeProductCount / _settings.BasketCapacity,
            0.0,
            1.0);
    }

    public double CalculateHeatingEfficiency(double basketFillRatio)
    {
        if (!double.IsFinite(basketFillRatio) || basketFillRatio < 0.0 || basketFillRatio > 1.0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(basketFillRatio),
                "Заполнение корзины должно находиться в диапазоне от 0 до 1.");
        }

        return 1.0 - _settings.MaxLoadHeatingPenalty * basketFillRatio;
    }

    public double CalculateAverageTemperature(IReadOnlyList<double> temperatureNodesC)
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

    /// <summary>
    /// Выполняет один шаг по времени для 1D-уравнения теплопроводности (МКЭ, линейные элементы,
    /// неявная схема Эйлера, 3-е краевое условие конвективного теплообмена на обеих границах).
    /// </summary>
    public IReadOnlyList<double> AdvanceTemperatureProfile(
        ProductType type,
        IReadOnlyList<double> currentNodesC,
        double airTemperatureC,
        double deltaSeconds,
        bool isInBasket,
        bool isFlipped,
        double basketFillRatio = 0.0)
    {
        ArgumentNullException.ThrowIfNull(currentNodesC);

        if (currentNodesC.Count != NodeCount)
        {
            throw new ArgumentException(
                $"Ожидалось {NodeCount} узлов сетки МКЭ, получено {currentNodesC.Count}.",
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

        if (!double.IsFinite(airTemperatureC))
        {
            throw new ArgumentOutOfRangeException(
                nameof(airTemperatureC),
                "Температура воздуха должна быть конечным числом.");
        }

        if (!double.IsFinite(deltaSeconds) || deltaSeconds < 0.0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(deltaSeconds),
                "Шаг времени должен быть конечным и неотрицательным.");
        }

        var heatingEfficiency = CalculateHeatingEfficiency(basketFillRatio);

        if (deltaSeconds == 0.0)
        {
            return currentNodesC;
        }

        var profile = _settings.GetProductProfile(type);
        var elementCount = _settings.FemElementCount;
        var n = NodeCount;
        var h = profile.ThicknessMeters / elementCount;
        var physicalDeltaSeconds = deltaSeconds * _settings.ThermalTimeScale;

        // Коэффициенты 3-го КУ на нижней (x = 0) и верхней (x = L) границах
        var (betaBottom, betaTop) = ResolveBoundaryConvection(
            profile,
            currentNodesC[0],
            currentNodesC[n - 1],
            airTemperatureC,
            isInBasket,
            isFlipped,
            heatingEfficiency);

        // Сборка трёхдиагональной СЛАУ: (M / dt + G + A_beta) * T^{n+1} = (M / dt) * T^n + b_beta
        var lower = new double[n];
        var diag = new double[n];
        var upper = new double[n];
        var rhs = new double[n];

        // Локальная сосредоточенная матрица масс (обеспечивает принцип максимума при любом dt)
        // и локальная матрица жёсткости линейного 1D-элемента
        var elementMass = 0.5 * profile.VolumetricHeatCapacityJPerM3K * h / physicalDeltaSeconds;
        var elementStiffness = profile.ThermalConductivityWPerMK / h;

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
        diag[0] += betaBottom;
        rhs[0] += betaBottom * airTemperatureC;

        diag[n - 1] += betaTop;
        rhs[n - 1] += betaTop * airTemperatureC;

        var nextNodes = SolveTridiagonal(lower, diag, upper, rhs);
        return Array.AsReadOnly(nextNodes);
    }

    private (double BetaBottom, double BetaTop) ResolveBoundaryConvection(
        ProductThermalProfile profile,
        double bottomSurfaceTempC,
        double topSurfaceTempC,
        double airTemperatureC,
        bool isInBasket,
        bool isFlipped,
        double heatingEfficiency)
    {
        if (!isInBasket)
        {
            return (
                profile.CoolingConvectionCoefficientWPerM2K,
                profile.CoolingConvectionCoefficientWPerM2K);
        }

        var activeHeatingBeta = profile.HeatingConvectionCoefficientWPerM2K * heatingEfficiency;
        var passiveHeatingBeta = activeHeatingBeta * _settings.PassiveSideConvectionFactor;

        var bottomHeatingBeta = isFlipped ? passiveHeatingBeta : activeHeatingBeta;
        var topHeatingBeta = isFlipped ? activeHeatingBeta : passiveHeatingBeta;

        var betaBottom = airTemperatureC >= bottomSurfaceTempC
            ? bottomHeatingBeta
            : profile.CoolingConvectionCoefficientWPerM2K;

        var betaTop = airTemperatureC >= topSurfaceTempC
            ? topHeatingBeta
            : profile.CoolingConvectionCoefficientWPerM2K;

        return (betaBottom, betaTop);
    }

    // Метод прогонки (Томаса) для строго диагонально доминирующей трёхдиагональной СЛАУ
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