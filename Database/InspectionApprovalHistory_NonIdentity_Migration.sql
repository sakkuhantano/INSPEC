/*
    SUPERSEDED - DO NOT RUN.

    Approval history no longer uses ApprovalEventID, identity or non-identity.
    The supported migration is:
      1. Inspection_Transaction_SeqNo_01_DataConversion.sql
      2. Inspection_Transaction_SeqNo_02_AlterLayout.sql

    This legacy script is intentionally disabled so it cannot rebuild the
    approval-history table between the two SeqNo migration phases.
*/
SET NOCOUNT ON;
RAISERROR('This migration is obsolete. Use the Inspection Transaction SeqNo migration scripts instead.',16,1);
RETURN;
