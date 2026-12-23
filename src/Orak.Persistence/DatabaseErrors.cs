using Microsoft.Data.SqlClient;

namespace Orak.Persistence;

public static class DatabaseErrors
{
    private const int DeadlockVictim = 1205;
    private const int InvalidObjectName = 208;

    /// <summary>
    /// Two transactions waited for each other and the database ended this one: it can be tried again from its start. A
    /// bulk update throws the error as it is, saving the context wraps it.
    /// </summary>
    public static bool IsDeadlock(Exception exception) =>
        NumberOf(exception) == DeadlockVictim;

    /// <summary>A table is not there, as between a new version and its migration.</summary>
    public static bool IsMissingTable(Exception exception) => NumberOf(exception) == InvalidObjectName;

    private static int? NumberOf(Exception exception) =>
        (exception as SqlException ?? exception.InnerException as SqlException)?.Number;
}
