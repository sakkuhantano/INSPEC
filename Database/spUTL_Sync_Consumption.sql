CREATE PROCEDURE spUTL_Sync_Consumption 
(
	@p_Dt [dbo].[Type_N_Tbl_C20] READONLY,	
	@p_UpdateUser VARCHAR(50)=''
)
AS

SET NOCOUNT ON 

DECLARE @tmp_Consumption TABLE 
(
	CompanyID VARCHAR(10), 
	LocationID VARCHAR(3), 
	[Type] VARCHAR(3),
	[Period] SMALLDATETIME,  
	MeterNo VARCHAR(50), 
	TenantID VARCHAR(10),
	SuiteNo VARCHAR(10),
	Beginning1 MONEY,
	Beginning2 MONEY,
	Ending1 MONEY,
	Ending2 MONEY,
	Remark VARCHAR(500),
	[FileName] VARCHAR(100), 
	FileType VARCHAR(50), 
	[Alias] VARCHAR(100),
	Wattage MONEY, PipeSize MONEY, MeterFactor MONEY, RateGroup VARCHAR(20)
)
INSERT @tmp_Consumption
SELECT C1, C2, C3, CAST(C4 AS SMALLDATETIME), C5, C13, C14, 
       CAST(C6 AS MONEY), CAST(C7 AS MONEY), CAST(C8 AS MONEY), CAST(C9 AS MONEY), C10,
       CASE WHEN C11 <> '' THEN
       REPLACE(REPLACE(REPLACE(REPLACE(CONVERT(VARCHAR, GETDATE(), 25), '-', ''), ' ', ''), ':', ''), '.', '')+CAST(ROW_NUMBER() OVER (ORDER BY (SELECT NULL)) AS VARCHAR(5))
       ELSE '' END,
       CASE WHEN C11 <> '' THEN (SELECT TOP 1 aa.val FROM dbo.SplitStringConvertToTable(A.C11,'.') aa ORDER BY aa.id DESC) ELSE '' END,
       CASE WHEN C11 <> '' THEN (SELECT TOP 1 LEFT(aa.val,100) FROM dbo.SplitStringConvertToTable(A.C11,'.') aa ORDER BY aa.id) ELSE '' END,
       CAST(C15 AS MONEY), CAST(C16 AS MONEY), CAST(C17 AS MONEY), C18
FROM @p_Dt A

--- VALIDASI
DECLARE @tmp_Error TABLE (CompanyID VARCHAR(10), LocationID VARCHAR(3), MeterNo VARCHAR(50), [Type] VARCHAR(3), ErrMsg VARCHAR(500))
INSERT @tmp_Error
SELECT A.CompanyID, A.LocationID, A.MeterNo, 'ELC', 'Has been uploaded' FROM @tmp_Consumption A 
JOIN UTL_T_ELC_Consumption AA ON A.CompanyID=AA.CompanyID AND A.LocationID=AA.LocationID AND A.MeterNo=AA.MeterNo AND A.Period=AA.Period
WHERE A.[Type]='ELC'
INSERT @tmp_Error
SELECT A.CompanyID, A.LocationID, A.MeterNo, 'AIR', 'Has been uploaded' FROM @tmp_Consumption A 
JOIN UTL_T_WTR_Consumption AA ON A.CompanyID=AA.CompanyID AND A.LocationID=AA.LocationID AND A.MeterNo=AA.MeterNo AND A.Period=AA.Period  
WHERE A.[Type]='AIR'
INSERT @tmp_Error
SELECT A.CompanyID, A.LocationID, A.MeterNo, 'GAS', 'Has been uploaded' FROM @tmp_Consumption A 
JOIN UTL_T_GAS_Consumption AA ON A.CompanyID=AA.CompanyID AND A.LocationID=AA.LocationID AND A.MeterNo=AA.MeterNo AND A.Period=AA.Period  
WHERE A.[Type]='GAS'
INSERT @tmp_Error
SELECT A.CompanyID, A.LocationID, A.MeterNo, 'ELC', 'Meter has been changed' FROM @tmp_Consumption A 
JOIN UTL_M_ELC_Meter B ON A.CompanyID=B.CompanyID AND A.LocationID=B.LocationID AND A.MeterNo=B.MeterNo AND B.Terminated='N' 
WHERE A.[Type]='ELC' AND (A.TenantID<>B.TenantID OR A.SuiteNo<>B.SuiteNo OR A.Wattage<>B.Wattage OR A.MeterFactor<>B.MeterFactor OR A.RateGroup<>B.RateGroup)
INSERT @tmp_Error
SELECT A.CompanyID, A.LocationID, A.MeterNo, 'AIR', 'Meter has been changed' FROM @tmp_Consumption A 
JOIN UTL_M_WTR_Meter B ON A.CompanyID=B.CompanyID AND A.LocationID=B.LocationID AND A.MeterNo=B.MeterNo AND B.Terminated='N' 
WHERE A.[Type]='AIR' AND (A.TenantID<>B.TenantID OR A.SuiteNo<>B.SuiteNo OR A.PipeSize<>B.PipeSize OR A.MeterFactor<>B.MeterFactor OR A.RateGroup<>B.RateGroup)
INSERT @tmp_Error
SELECT A.CompanyID, A.LocationID, A.MeterNo, 'GAS', 'Meter has been changed' FROM @tmp_Consumption A 
JOIN UTL_M_GAS_Meter B ON A.CompanyID=B.CompanyID AND A.LocationID=B.LocationID AND A.MeterNo=B.MeterNo AND B.Terminated='N' 
WHERE A.[Type]='GAS' AND (A.TenantID<>B.TenantID OR A.SuiteNo<>B.SuiteNo OR A.MeterFactor<>B.MeterFactor OR A.RateGroup<>B.RateGroup)
INSERT @tmp_Error
SELECT DISTINCT A.CompanyID, A.LocationID, A.MeterNo, 'ELC', 'Meter terminated' FROM @tmp_Consumption A 
JOIN UTL_M_ELC_Meter B ON A.CompanyID=B.CompanyID AND A.LocationID=B.LocationID AND A.MeterNo=B.MeterNo AND B.Terminated='Y' 
WHERE A.[Type]='ELC' AND NOT EXISTS (SELECT * FROM UTL_M_ELC_Meter BB WHERE BB.Terminated='N' AND A.CompanyID=BB.CompanyID AND A.LocationID=BB.LocationID AND A.MeterNo=BB.MeterNo)
INSERT @tmp_Error
SELECT DISTINCT A.CompanyID, A.LocationID, A.MeterNo, 'AIR', 'Meter terminated' FROM @tmp_Consumption A 
JOIN UTL_M_WTR_Meter B ON A.CompanyID=B.CompanyID AND A.LocationID=B.LocationID AND A.MeterNo=B.MeterNo AND B.Terminated='Y' 
WHERE A.[Type]='AIR' AND NOT EXISTS (SELECT * FROM UTL_M_WTR_Meter BB WHERE BB.Terminated='N' AND A.CompanyID=BB.CompanyID AND A.LocationID=BB.LocationID AND A.MeterNo=BB.MeterNo)
INSERT @tmp_Error
SELECT DISTINCT A.CompanyID, A.LocationID, A.MeterNo, 'GAS', 'Meter terminated' FROM @tmp_Consumption A 
JOIN UTL_M_GAS_Meter B ON A.CompanyID=B.CompanyID AND A.LocationID=B.LocationID AND A.MeterNo=B.MeterNo AND B.Terminated='Y' 
WHERE A.[Type]='GAS' AND NOT EXISTS (SELECT * FROM UTL_M_GAS_Meter BB WHERE BB.Terminated='N' AND A.CompanyID=BB.CompanyID AND A.LocationID=BB.LocationID AND A.MeterNo=BB.MeterNo)
--- END VALIDASI

INSERT INTO UTL_T_ELC_Consumption
(CompanyID,LocationID,MeterNo,[Period],Beginning1,Beginning2,Ending1,Ending2,MeterUsage1,MeterUsage2,
FeeMeter,FeeUsage1,FeeUsage2,FeeBPJU,FeeDiscount,FeeAdmin,TotalAmount,PrintCode,[Status],
BatasEnergy,BatasDaya,DisinsentifEnergy,TenantID,RateGroup,MeterFactor,Wattage,OtherCharges,
UpdateUser,UpdateDate,Anomali,SuiteNo,KWHCharges1,KWHCharges2,BillNo,ARBillNo,SendNo,Remark,
[FileName],Alias,FileType)
SELECT A.CompanyID, a.LocationID, a.MeterNo, a.Period, a.Beginning1, a.Beginning2, a.Ending1, a.Ending2, b.MeterUsage1, b.MeterUsage2,
b.FeeMeter, b.FeeUsage1, b.FeeUsage2, b.BPJU, b.Discount, b.FeeAdmin, b.TotalAmount, 0, 0, 
0, 0, 0, B.TenantID, B.RateGroup, B.MeterFactor, B.Wattage, 0,
@p_UpdateUser, GETDATE(), '', a.SuiteNo, b.KWHCharges1, b.KWHCharges2,'','','',a.Remark,
a.[FileName], a.Alias, a.FileType
FROM @tmp_Consumption A
CROSS APPLY dbo.UTL_CalculateELC_Bill(a.CompanyID,a.LocationID,a.TenantID,a.MeterNo,
									CONVERT(VARCHAR(6),a.Period,112),a.Beginning1,a.Ending1,
									a.Beginning2,a.Ending2,DEFAULT) B
WHERE NOT EXISTS (SELECT * FROM @tmp_Error e 
                  WHERE e.CompanyID=a.CompanyID AND e.LocationID=a.LocationID AND e.MeterNo=a.MeterNo AND e.[Type]='ELC')
AND a.[Type]='ELC'

INSERT INTO UTL_T_WTR_Consumption
(CompanyID,LocationID,MeterNo,[Period],Beginning,Ending,MeterUsage,FeeMeter,FeeMaintenance,FeeUsage,FeeAdmin,
TotalAmount,PrintCode,[Status],UpdateUser,UpdateDate,Anomali,TenantID,SuiteNo,RateGroup,MeterFactor,PipeSize,
MeterUsage1,MeterUsage2,MeterUsage3,MeterUsage4,MeterUsage5,MeterUsage6,
FeeUsage1,FeeUsage2,FeeUsage3,FeeUsage4,FeeUsage5,FeeUsage6,
BillNo,ARBillNo,SendNo,Remark,[FileName],Alias,FileType)
SELECT A.CompanyID, a.LocationID, a.MeterNo, a.Period, a.Beginning1, a.Ending1, b.MeterUsage, b.FeeMeter, b.FeeMaintenance, b.FeeUsage, b.FeeAdmin,
b.TotalAmount, 0, 0, @p_UpdateUser, GETDATE(), '', a.TenantID, a.SuiteNo, b.RateGroup, b.MeterFactor, b.PipeSize,
b.MeterUsage1, b.MeterUsage2, b.MeterUsage3, b.MeterUsage4, b.MeterUsage5, b.MeterUsage6,
b.FeeUsage1, b.FeeUsage2, b.FeeUsage3, b.FeeUsage4, b.FeeUsage5, b.FeeUsage6,
'', '', '', a.Remark, a.[FileName], a.Alias, a.FileType
FROM @tmp_Consumption A
CROSS APPLY dbo.UTL_CalculateWTR_Bill(a.CompanyID,a.LocationID,a.TenantID,a.MeterNo,
									CONVERT(VARCHAR(6),a.Period,112),a.Beginning1,a.Ending1,DEFAULT) B
WHERE NOT EXISTS (SELECT * FROM @tmp_Error e 
                  WHERE e.CompanyID=a.CompanyID AND e.LocationID=a.LocationID AND e.MeterNo=a.MeterNo AND e.[Type]='AIR')
AND a.[Type]='AIR'

INSERT INTO UTL_T_GAS_Consumption
(CompanyID,LocationID,MeterNo,Period,Beginning,EndingMid,Ending,MeterUsage,FeeUsage,TotalAmount,
PrintCode,[Status],UpdateUser,UpdateDate,Anomali,TenantID,SuiteNo,RateGroup,MeterFactor,
BillNo,ARBillNo,SendNo,Remark,[FileName],Alias,FileType)
SELECT A.CompanyID, a.LocationID, a.MeterNo, a.Period, a.Beginning1, 0, a.Ending1, b.MeterUsage, b.TotalAmount, b.TotalAmount,
0,0,@p_UpdateUser,GETDATE(),'',a.TenantID,A.SuiteNo, b.RateGroup, b.MeterFactor, 
'', '', '', a.Remark, a.[FileName], a.Alias, a.FileType
FROM @tmp_Consumption A
CROSS APPLY dbo.UTL_CalculateGAS_Bill(a.CompanyID,a.LocationID,a.TenantID,a.MeterNo,
									CONVERT(VARCHAR(6),a.Period,112),a.Beginning1,a.Ending1,DEFAULT) B
WHERE NOT EXISTS (SELECT * FROM @tmp_Error e 
                  WHERE e.CompanyID=a.CompanyID AND e.LocationID=a.LocationID AND e.MeterNo=a.MeterNo AND e.[Type]='GAS')
AND a.[Type]='GAS'

SELECT * FROM @tmp_Consumption AS tc
SELECT * FROM @tmp_Error AS te
