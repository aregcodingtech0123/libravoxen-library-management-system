using System.Reflection;
using Microsoft.Data.SqlClient;

namespace Libravoxen.UnitTests.Infrastructure;

internal static class SqlExceptionTestFactory
{
    public static SqlException Create(int number, string message)
    {
        var errorCollection = Activator.CreateInstance(
            typeof(SqlErrorCollection),
            nonPublic: true)!;
        var error = CreateSqlError(number, message);
        typeof(SqlErrorCollection)
            .GetMethod("Add", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(errorCollection, [error]);

        var createMethods = typeof(SqlException)
            .GetMethods(BindingFlags.Static | BindingFlags.NonPublic)
            .Where(m => m.Name == "CreateException"
                && m.GetParameters()[0].ParameterType == typeof(SqlErrorCollection))
            .OrderBy(m => m.GetParameters().Length)
            .ToArray();

        foreach (var createMethod in createMethods)
        {
            var parameters = createMethod.GetParameters();
            var args = new object?[parameters.Length];
            args[0] = errorCollection;
            if (parameters.Length > 1)
            {
                args[1] = "17.0.0";
            }

            if (parameters.Length > 2)
            {
                args[2] = null;
            }

            if (parameters.Length > 3)
            {
                for (var i = 3; i < parameters.Length; i++)
                {
                    args[i] = parameters[i].ParameterType.IsValueType
                        ? Activator.CreateInstance(parameters[i].ParameterType)
                        : null;
                }
            }

            try
            {
                return (SqlException)createMethod.Invoke(null, args)!;
            }
            catch (TargetInvocationException)
            {
                // Try the next overload.
            }
        }

        throw new InvalidOperationException("Could not construct SqlException for unit tests.");
    }

    private static SqlError CreateSqlError(int number, string message)
    {
        var ctors = typeof(SqlError).GetConstructors(BindingFlags.Instance | BindingFlags.NonPublic);
        var ctor = ctors.First(c => c.GetParameters().Length >= 8);
        var parameters = ctor.GetParameters();
        var args = new object?[parameters.Length];
        args[0] = number;
        args[1] = (byte)0;
        args[2] = (byte)0;
        args[3] = string.Empty;
        args[4] = message;
        args[5] = string.Empty;
        args[6] = 0;
        if (parameters.Length > 7)
        {
            args[7] = null;
        }

        if (parameters.Length > 8)
        {
            args[8] = null;
        }

        return (SqlError)ctor.Invoke(args)!;
    }
}