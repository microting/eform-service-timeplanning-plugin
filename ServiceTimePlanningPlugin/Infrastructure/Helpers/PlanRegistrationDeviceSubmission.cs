// Copyright (c) 2007 - 2026 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.

#nullable enable
namespace ServiceTimePlanningPlugin.Infrastructure.Helpers;

using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microting.eForm.Infrastructure.Constants;
using Microting.TimePlanningBase.Infrastructure.Data;
using Microting.TimePlanningBase.Infrastructure.Data.Entities;
using Microting.TimePlanningBase.Infrastructure.Helpers;

/// <summary>
/// The part of EFormCompletedHandler that touches the plan: once the device
/// submission has been written onto the day's row, compute that day's hours
/// and flex, save it, and carry the balance to the worker's later rows.
///
/// Split out of the handler so it can be tested without the eForm SDK: the
/// handler needs an SDK Core (cases, fields, field values) only to READ the
/// submission, never to compute anything from it.
/// </summary>
public static class PlanRegistrationDeviceSubmission
{
    /// <param name="timePlanning">
    /// The submitted day's row, already persisted and tracked by
    /// <paramref name="dbContext"/>.
    /// </param>
    /// <param name="assignedSite">The worker's AssignedSite, or null when none exists.</param>
    public static async Task ApplyAsync(
        TimePlanningPnDbContext dbContext, AssignedSite? assignedSite, PlanRegistration timePlanning)
    {
        // ONE query, in-memory lookups: resolves the mode that was in force
        // when each row was REGISTERED. Used here only to resolve the
        // SUBMITTED row's mode (and its predecessor's) for that row's own
        // chain -- never the site's CURRENT flag. RunForwardAsync below builds
        // its own timeline for the rows after it. See OneMinuteModeTimeline.
        var oneMinuteTimeline = await OneMinuteModeTimeline.BuildAsync(dbContext, assignedSite);
        var rowIsOneMinute = oneMinuteTimeline.WasOneMinuteForRow(timePlanning);

        var preTimePlanning =
            await dbContext.PlanRegistrations.AsNoTracking()
                .Where(x => x.Date < timePlanning.Date && x.SdkSitId == timePlanning.SdkSitId)
                .Where(x => x.WorkflowState != Constants.WorkflowStates.Removed)
                .OrderByDescending(x => x.Date).FirstOrDefaultAsync();

        if (rowIsOneMinute)
        {
            FlexChain.ApplyNettoFlexChainSecondPrecision(
                timePlanning, preTimePlanning, oneMinuteTimeline.WasOneMinuteFor(preTimePlanning));
        }
        else
        {
            // The one five-minute hours computation (shifts 1-5). A shift
            // counts only once it has a stop at or after its start, so an
            // open shift is 0 hours, never negative (R1).
            timePlanning.NettoHours = FlexChain.ComputeNettoMinutesFlagOff(timePlanning) / 60.0;

            FlexChain.ApplyNettoFlexChainDecimal(timePlanning, preTimePlanning);
        }

        await timePlanning.Update(dbContext);

        // R4: carry the balance from the submitted day to the worker's last
        // row (future pre-created days included). The walk starts AT the
        // submitted day: it re-chains that day from its stored hours, which
        // were just computed above, so the day is normally left unchanged and
        // not re-written. It never recomputes a day's hours (R2); the old
        // loop here re-derived later one-minute rows' hours from their device
        // stamps. It skips reconciled days (R5) and writes only rows whose
        // balance actually changed.
        var changed = await FlexChainRecompute.RunForwardAsync(
            dbContext, assignedSite, timePlanning.SdkSitId, timePlanning.Date);
        Console.WriteLine(
            $"info: carried the flex balance forward over {changed} registration(s) for site {timePlanning.SdkSitId} from {timePlanning.Date:yyyy-MM-dd}");
    }
}
