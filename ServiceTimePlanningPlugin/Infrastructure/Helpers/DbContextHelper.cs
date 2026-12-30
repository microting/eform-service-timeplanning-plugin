// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.

namespace ServiceTimePlanningPlugin.Infrastructure.Helpers;

using System;
using Interceptors;
using Microsoft.EntityFrameworkCore;
using Microting.TimePlanningBase.Infrastructure.Data;

public class DbContextHelper
{
    private string ConnectionString { get;}

    public DbContextHelper(string connectionString)
    {
        ConnectionString = connectionString;
    }

    /// <summary>
    /// Every production context in this service is built here, so this is
    /// where the reconciled-day lock is attached: no background job can write
    /// a day the web refuses to.
    /// </summary>
    public TimePlanningPnDbContext GetDbContext()
    {
        var optionsBuilder = new DbContextOptionsBuilder<TimePlanningPnDbContext>();

        // The same options TimePlanningPnContextFactory.CreateDbContext sets
        // (this used to call it), which offers no way to add an interceptor.
        // The server version stays hardcoded: ServerVersion.AutoDetect OPENS A
        // CONNECTION and runs a version query, and the jobs call this once per
        // site per run.
        optionsBuilder.UseMySql(
            ConnectionString,
            new MariaDbServerVersion(new Version(10, 5, 0)),
            mySqlOptionsAction: builder => { builder.EnableRetryOnFailure(); });

        optionsBuilder.AddInterceptors(ReconciledDayLockInterceptor.Instance);

        return new TimePlanningPnDbContext(optionsBuilder.Options);
    }
}