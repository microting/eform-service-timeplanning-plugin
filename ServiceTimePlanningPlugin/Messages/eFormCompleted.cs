// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.
namespace ServiceTimePlanningPlugin.Messages;

public class eFormCompleted
{
    public int CheckUid { get; protected set; }
    public int SiteId { get; protected set; }

    public eFormCompleted(int checkUid, int siteId)
    {
        CheckUid = checkUid;
        SiteId = siteId;
    }
}