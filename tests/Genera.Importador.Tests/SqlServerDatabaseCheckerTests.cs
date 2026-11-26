using Genera.Importador.Database;

namespace Genera.Importador.Tests;

public sealed class SqlServerDatabaseCheckerTests
{
    [Fact]
    public void AcceptsOnlyTheExpectedDatabaseName()
    {
        Assert.True(SqlServerDatabaseChecker.IsExpectedDatabaseName("PruebaGenera"));
        Assert.False(SqlServerDatabaseChecker.IsExpectedDatabaseName("master"));
        Assert.False(SqlServerDatabaseChecker.IsExpectedDatabaseName("pruebagenera"));
        Assert.False(SqlServerDatabaseChecker.IsExpectedDatabaseName(null));
    }

    [Fact]
    public void ClassifiesMissingWorker()
    {
        var decision = AttendanceDatabaseClassifier.Classify(worker: null, duplicateMarkExists: false);

        Assert.Equal(AttendanceDatabaseDecision.WorkerNotFound, decision);
        Assert.Contains("No existe", AttendanceDatabaseClassifier.GetRejectionReason(decision));
    }

    [Fact]
    public void ClassifiesInactiveWorker()
    {
        var worker = new DatabaseWorker(17, EmpresaId: 1, Activo: false);

        var decision = AttendanceDatabaseClassifier.Classify(worker, duplicateMarkExists: false);

        Assert.Equal(AttendanceDatabaseDecision.WorkerInactive, decision);
        Assert.Contains("inactivo", AttendanceDatabaseClassifier.GetRejectionReason(decision));
    }

    [Fact]
    public void ClassifiesWorkerFromAnotherCompany()
    {
        var worker = new DatabaseWorker(18, EmpresaId: 2, Activo: true);

        var decision = AttendanceDatabaseClassifier.Classify(worker, duplicateMarkExists: false);

        Assert.Equal(AttendanceDatabaseDecision.WorkerOutsideCompany, decision);
        Assert.Contains("empresa 1", AttendanceDatabaseClassifier.GetRejectionReason(decision));
    }

    [Fact]
    public void ClassifiesExistingDatabaseMarkAsDuplicate()
    {
        var worker = new DatabaseWorker(19, EmpresaId: 1, Activo: true);

        var decision = AttendanceDatabaseClassifier.Classify(worker, duplicateMarkExists: true);

        Assert.Equal(AttendanceDatabaseDecision.DuplicateMark, decision);
        Assert.Contains("ya existe", AttendanceDatabaseClassifier.GetRejectionReason(decision));
    }
}
