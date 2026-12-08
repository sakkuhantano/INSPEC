ALTER PROCEDURE sp_UTL_UploadConsumption1   
(
--DECLARE
	@companyid VARCHAR(10)='', 
	@locationid VARCHAR(3)='', 
	@typeELC VARCHAR(1)='', 
	@typeWTR VARCHAR(1)='', 
	@typeGAS VARCHAR(1)='',    
	@TenantIDFrom VARCHAR(10)='', 
	@TenantIDThru VARCHAR(10)='', 
	@SuiteNoFrom VARCHAR(10)='', 
	@SuiteNoThru VARCHAR(10)='',
	@Period SMALLDATETIME='',
	@LastSync SMALLDATETIME=''
)      

AS    
-- sp_UTL_UploadConsumption1 'I00020022','L01',1,1,1,'','','',''
-- sp_UTL_UploadConsumption1 @companyid='I00020022', @locationid='L01', @typeELC=1, @typeWTR=1, @typeGAS=1, @Period='2025-09-30', @LastSync='2026-07-27 13:02:03.013'

SET NOCOUNT ON 
DECLARE @ActivePeriodUTL SMALLDATETIME=(
											SELECT map.ActivePeriod 
											FROM M_Active_Period map
											WHERE map.AutoNum = 'UTL'+@companyid+@locationid
										)
DECLARE @ActivePeriodUTL_1 SMALLDATETIME =DATEADD(MONTH,-1,@ActivePeriodUTL+1)-1

CREATE TABLE #tmpMeter
(
	companyid VARCHAR(10), MeterNo VARCHAR(50), Awal1 INT, Akhir1 INT, Awal2 INT, Akhir2 INT, Golongan VARCHAR(20), IDGrup VARCHAR(3), Flag VARCHAR(1),
	Urutan VARCHAR(5), MeterNo1 VARCHAR(20), TenantID VARCHAR(10), SuiteNo VARCHAR(10), MeterFactor MONEY, LastUpdate DATETIME,
	LocationID VARCHAR(3), ActivePeriod SMALLDATETIME, TenantName VARCHAR(500), [Status] VARCHAR(20), FullDownload BIT, Remark VARCHAR(500),
	Wattage MONEY, PipeSize MONEY
)

IF @LastSync<>'' AND @Period<>@ActivePeriodUTL
BEGIN
INSERT #tmpMeter
SELECT a.companyid, MeterNo, Awal1, Akhir1, Awal2, Akhir2, Golongan, IDGrup, Flag,
Urutan, MeterNo1, a.TenantID, a.SuiteNo, MeterFactor, LastUpdate,
a.LocationID, ActivePeriod=@ActivePeriodUTL,
TenantName=CASE WHEN a.LocationID<>'L01' OR a.companyid='N00042032' OR tmgi.IsExhibition=1 THEN tmgi.TenantName ELSE tmgi.TradeName END,  
[Status] ='SYNCED', FullDownload=1, Remark, Wattage, PipeSize 
FROM
(   
SELECT companyid, MeterNo=RIGHT('0000000000'+MeterNo,10),    
Awal1=cast(a.Beginning1 AS int), Akhir1=CAST(a.Ending1 AS INT), Awal2=cast(a.Beginning2 AS INT), Akhir2=CAST(a.Ending2 AS INT), Golongan=a.RateGroup, IDGrup='ELC', Flag=WBP, Urutan=RIGHT('00000'+cast(ROW_NUMBER() OVER ( ORDER BY meterno) AS VARCHAR(5)),5), MeterNo1=MeterNo, TenantID, a.SuiteNo, a.MeterFactor,
LastUpdate=a.UpdateDate, a.LocationID, ISNULL(a.Remark,'') Remark, a.Wattage, 0 PipeSize
FROM utl_t_elc_consumption a, utl_m_elc_rate b WHERE companyid=@companyid and locationid=@locationid and a.rategroup=b.rategroup and b.isactive=1 AND a.Period=@ActivePeriodUTL  
AND a.TenantID BETWEEN CASE WHEN @TenantIDFrom='' THEN a.TenantID ELSE @TenantIDFrom END AND CASE WHEN @TenantIDThru='' THEN a.TenantID ELSE @TenantIDThru END
AND a.SuiteNo BETWEEN CASE WHEN @SuiteNoFrom='' THEN a.SuiteNo ELSE @SuiteNoFrom END AND CASE WHEN @SuiteNoThru='' THEN a.SuiteNo ELSE @SuiteNoThru END
AND @typeELC=1
UNION ALL     
SELECT companyid, MeterNo=RIGHT('0000000000'+MeterNo,10),    
Awal1=cast(a.Beginning AS int), Akhir1=CAST(a.Ending AS INT), Awal2=0, Akhir2=0, Golongan=a.RateGroup, IDGrup='AIR', Flag='N', Urutan=RIGHT('00000'+cast(ROW_NUMBER() OVER ( ORDER BY meterno) AS VARCHAR(5)),5), MeterNo1=MeterNo, TenantID, a.SuiteNo, a.MeterFactor,
LastUpdate=a.UpdateDate, a.LocationID, ISNULL(a.Remark,'') Remark, 0 Wattage, a.PipeSize
FROM utl_t_wtr_consumption a, UTL_M_WTR_H_Rate b WHERE companyid=@companyid and locationid=@locationid AND a.RateGroup=b.rategroup AND b.isactive=1 AND a.Period=@ActivePeriodUTL
AND a.TenantID BETWEEN CASE WHEN @TenantIDFrom='' THEN a.TenantID ELSE @TenantIDFrom END AND CASE WHEN @TenantIDThru='' THEN a.TenantID ELSE @TenantIDThru END
AND a.SuiteNo BETWEEN CASE WHEN @SuiteNoFrom='' THEN a.SuiteNo ELSE @SuiteNoFrom END AND CASE WHEN @SuiteNoThru='' THEN a.SuiteNo ELSE @SuiteNoThru END
AND @typeWTR=1        
UNION ALL    
SELECT companyid, MeterNo=RIGHT('0000000000'+MeterNo,10),    
Awal1=cast(Beginning AS int), Akhir1=CAST(a.Ending AS INT), Awal2=0, Akhir2=0, Golongan=a.RateGroup, IDGrup='GAS', Flag='N', Urutan=RIGHT('00000'+cast(ROW_NUMBER() OVER ( ORDER BY meterno) AS VARCHAR(5)),5), MeterNo1=MeterNo, TenantID, a.SuiteNo, a.MeterFactor,
LastUpdate=a.UpdateDate, a.LocationID, ISNULL(a.Remark,'') Remark, 0 Wattage, 0 PipeSize
FROM utl_t_gas_consumption a, UTL_M_GAS_Rate b WHERE companyid=@companyid and locationid=@locationid AND a.RateGroup=b.rategroup AND b.isactive=1 AND a.Period=@ActivePeriodUTL
AND a.TenantID BETWEEN CASE WHEN @TenantIDFrom='' THEN a.TenantID ELSE @TenantIDFrom END AND CASE WHEN @TenantIDThru='' THEN a.TenantID ELSE @TenantIDThru END
AND a.SuiteNo BETWEEN CASE WHEN @SuiteNoFrom='' THEN a.SuiteNo ELSE @SuiteNoFrom END AND CASE WHEN @SuiteNoThru='' THEN a.SuiteNo ELSE @SuiteNoThru END
AND @typeGAS=1        
) a JOIN THD_M_GeneralInformation AS tmgi ON a.companyid=tmgi.CompanyID AND a.LocationID=tmgi.LocationID AND a.TenantID=tmgi.TenantID
END
--- 

INSERT #tmpMeter
SELECT a.companyid, MeterNo, Awal1, Akhir1, Awal2, Akhir2, Golongan, IDGrup, Flag,
Urutan, MeterNo1, a.TenantID, a.SuiteNo, MeterFactor, LastUpdate,
a.LocationID, ActivePeriod=@ActivePeriodUTL,
TenantName=CASE WHEN a.LocationID<>'L01' OR a.companyid='N00042032' OR tmgi.IsExhibition=1 THEN tmgi.TenantName ELSE tmgi.TradeName END,  
[Status] ='NEW', FullDownload=CASE WHEN @Period<>@ActivePeriodUTL THEN 1 ELSE 0 END, Remark='', Wattage, PipeSize 
FROM
(   
SELECT companyid, MeterNo=RIGHT('0000000000'+MeterNo,10),    
Awal1=cast(Beginning1 AS int), Akhir1=0, Awal2=cast(Beginning2 AS INT), Akhir2=0, Golongan=a.RateGroup, IDGrup='ELC', Flag=WBP, Urutan=RIGHT('00000'+cast(ROW_NUMBER() OVER ( ORDER BY meterno) AS VARCHAR(5)),5), MeterNo1=MeterNo, TenantID, a.SuiteNo, a.MeterFactor,
LastUpdate=ISNULL((SELECT TOP 1 utec.UpdateDate FROM UTL_T_ELC_Consumption AS utec WHERE utec.CompanyID=a.CompanyID AND utec.LocationID=a.LocationID AND utec.MeterNo=a.MeterNo AND utec.Period<@ActivePeriodUTL ORDER BY utec.Period DESC),''), a.LocationID,
a.Wattage, 0 PipeSize
FROM utl_m_elc_meter a, utl_m_elc_rate b WHERE companyid=@companyid and locationid=@locationid and a.rategroup=b.rategroup and terminated='n' and b.isactive=1 AND @ActivePeriodUTL>=b.StartPeriod  
AND a.TenantID BETWEEN CASE WHEN @TenantIDFrom='' THEN a.TenantID ELSE @TenantIDFrom END AND CASE WHEN @TenantIDThru='' THEN a.TenantID ELSE @TenantIDThru END
AND a.SuiteNo BETWEEN CASE WHEN @SuiteNoFrom='' THEN a.SuiteNo ELSE @SuiteNoFrom END AND CASE WHEN @SuiteNoThru='' THEN a.SuiteNo ELSE @SuiteNoThru END
AND @typeELC=1
AND (
	(a.LocationID<>'L01' AND EXISTS (SELECT * FROM THD_M_AgreementInformation tmai 
	                                 WHERE tmai.CompanyID=a.CompanyID AND tmai.LocationID=a.LocationID 
	                                 AND tmai.TenantID=a.TenantID AND tmai.SuiteNo=a.SuiteNo 
	                                 AND CONVERT(VARCHAR(6),tmai.LeaseTermDate,112)>=CONVERT(VARCHAR(6),@ActivePeriodUTL_1,112)
									)
	) 
	OR a.LocationID='L01'
)
UNION ALL     
SELECT companyid, MeterNo=RIGHT('0000000000'+MeterNo,10),    
Awal1=cast(Beginning AS int), Akhir1=0, Awal2=0, Akhir2=0, Golongan=a.RateGroup, IDGrup='AIR', Flag='N', Urutan=RIGHT('00000'+cast(ROW_NUMBER() OVER ( ORDER BY meterno) AS VARCHAR(5)),5), MeterNo1=MeterNo, TenantID, a.SuiteNo, a.MeterFactor,
LastUpdate=ISNULL((SELECT TOP 1 utec.UpdateDate FROM UTL_T_WTR_Consumption AS utec WHERE utec.CompanyID=a.CompanyID AND utec.LocationID=a.LocationID AND utec.MeterNo=a.MeterNo AND utec.Period<@ActivePeriodUTL ORDER BY utec.Period DESC),''), a.LocationID,
0 Wattage, a.PipeSize
FROM utl_m_wtr_meter a, UTL_M_WTR_H_Rate b WHERE terminated='n' and companyid=@companyid and locationid=@locationid AND a.RateGroup=b.rategroup AND b.isactive=1 AND @ActivePeriodUTL>=b.StartPeriod
AND a.TenantID BETWEEN CASE WHEN @TenantIDFrom='' THEN a.TenantID ELSE @TenantIDFrom END AND CASE WHEN @TenantIDThru='' THEN a.TenantID ELSE @TenantIDThru END
AND a.SuiteNo BETWEEN CASE WHEN @SuiteNoFrom='' THEN a.SuiteNo ELSE @SuiteNoFrom END AND CASE WHEN @SuiteNoThru='' THEN a.SuiteNo ELSE @SuiteNoThru END
AND @typeWTR=1        
AND (
	(a.LocationID<>'L01' AND EXISTS (SELECT * FROM THD_M_AgreementInformation tmai 
	                                 WHERE tmai.CompanyID=a.CompanyID AND tmai.LocationID=a.LocationID 
	                                 AND tmai.TenantID=a.TenantID AND tmai.SuiteNo=a.SuiteNo 
	                                 AND CONVERT(VARCHAR(6),tmai.LeaseTermDate,112)>=CONVERT(VARCHAR(6),@ActivePeriodUTL_1,112)
	)
	) 
	OR a.LocationID='L01'
)
UNION ALL    
SELECT companyid, MeterNo=RIGHT('0000000000'+MeterNo,10),    
Awal1=cast(Beginning AS int), Akhir1=0, Awal2=0, Akhir2=0, Golongan=a.RateGroup, IDGrup='GAS', Flag='N', Urutan=RIGHT('00000'+cast(ROW_NUMBER() OVER ( ORDER BY meterno) AS VARCHAR(5)),5), MeterNo1=MeterNo, TenantID, a.SuiteNo, a.MeterFactor,
LastUpdate=ISNULL((SELECT TOP 1 utec.UpdateDate FROM UTL_T_GAS_Consumption AS utec WHERE utec.CompanyID=a.CompanyID AND utec.LocationID=a.LocationID AND utec.MeterNo=a.MeterNo AND utec.Period<@ActivePeriodUTL ORDER BY utec.Period DESC),''), a.LocationID,
0 Wattage, 0 PipeSize
FROM utl_m_gas_meter a, UTL_M_GAS_Rate b WHERE terminated='n' and companyid=@companyid and locationid=@locationid AND a.RateGroup=b.rategroup AND b.isactive=1 AND @ActivePeriodUTL>=b.StartPeriod
AND a.TenantID BETWEEN CASE WHEN @TenantIDFrom='' THEN a.TenantID ELSE @TenantIDFrom END AND CASE WHEN @TenantIDThru='' THEN a.TenantID ELSE @TenantIDThru END
AND a.SuiteNo BETWEEN CASE WHEN @SuiteNoFrom='' THEN a.SuiteNo ELSE @SuiteNoFrom END AND CASE WHEN @SuiteNoThru='' THEN a.SuiteNo ELSE @SuiteNoThru END
AND @typeGAS=1        
AND (
	(a.LocationID<>'L01' AND EXISTS (SELECT * FROM THD_M_AgreementInformation tmai 
	                                 WHERE tmai.CompanyID=a.CompanyID AND tmai.LocationID=a.LocationID 
	                                 AND tmai.TenantID=a.TenantID AND tmai.SuiteNo=a.SuiteNo 
	                                 AND CONVERT(VARCHAR(6),tmai.LeaseTermDate,112)>=CONVERT(VARCHAR(6),@ActivePeriodUTL_1,112)
									)
	) 
	OR a.LocationID='L01'
)
) a JOIN THD_M_GeneralInformation AS tmgi ON a.companyid=tmgi.CompanyID AND a.LocationID=tmgi.LocationID AND a.TenantID=tmgi.TenantID
WHERE @ActivePeriodUTL>@Period
AND NOT EXISTS (SELECT * FROM #tmpMeter mm 
                WHERE mm.companyid=a.companyid AND mm.LocationID=a.LocationID AND mm.MeterNo1=a.MeterNo1
				AND mm.IDGrup=a.IDGrup)


IF @Period<>'' AND @Period=@ActivePeriodUTL 
BEGIN
SELECT * INTO #tmpMeter_1 FROM
(
SELECT a.companyid, MeterNo,    
Awal1=cast(Beginning1 AS int), Akhir1=0, Awal2=cast(Beginning2 AS INT), Akhir2=0, Golongan=a.RateGroup, IDGrup='ELC', Flag=WBP, Urutan='', MeterNo1=MeterNo, a.TenantID, a.SuiteNo, a.MeterFactor,
LastUpdate=ISNULL((SELECT TOP 1 utec.UpdateDate FROM UTL_T_ELC_Consumption AS utec WHERE utec.CompanyID=a.CompanyID AND utec.LocationID=a.LocationID AND utec.MeterNo=a.MeterNo AND utec.Period<@ActivePeriodUTL ORDER BY utec.Period DESC),''), a.LocationID
, ActivePeriod=@ActivePeriodUTL, 
TenantName=CASE WHEN a.LocationID<>'L01' OR a.companyid='N00042032' OR tmgi.IsExhibition=1 THEN tmgi.TenantName ELSE tmgi.TradeName END, 
[Status]=CASE WHEN a.Terminated='Y' THEN 'DELETED' ELSE 'NEW' END
, SeqNo= ROW_NUMBER() OVER (PARTITION BY a.CompanyID, a.LocationID, a.MeterNo ORDER BY (CASE WHEN a.Terminated='N' THEN GETDATE() ELSE a.EndDate END) DESC),
a.Wattage, 0 PipeSize
FROM utl_m_elc_meter a JOIN utl_m_elc_rate b ON a.rategroup=b.rategroup 
JOIN THD_M_GeneralInformation AS tmgi ON a.companyid=tmgi.CompanyID AND a.LocationID=tmgi.LocationID AND a.TenantID=tmgi.TenantID
WHERE a.companyid=@companyid and a.locationid=@locationid and b.isactive=1
AND a.UpdateDate>@LastSync  
AND @typeELC=1
UNION ALL
SELECT a.companyid, MeterNo,    
Awal1=cast(Beginning AS int), Akhir1=0, Awal2=0, Akhir2=0, Golongan=a.RateGroup, IDGrup='AIR', Flag='N', Urutan='', MeterNo1=MeterNo, a.TenantID, a.SuiteNo, a.MeterFactor,
LastUpdate=ISNULL((SELECT TOP 1 utec.UpdateDate FROM UTL_T_WTR_Consumption AS utec WHERE utec.CompanyID=a.CompanyID AND utec.LocationID=a.LocationID AND utec.MeterNo=a.MeterNo AND utec.Period<@ActivePeriodUTL ORDER BY utec.Period DESC),''), a.LocationID
, ActivePeriod=@ActivePeriodUTL, 
TenantName=CASE WHEN a.LocationID<>'L01' OR a.companyid='N00042032' OR tmgi.IsExhibition=1 THEN tmgi.TenantName ELSE tmgi.TradeName END, 
[Status]=CASE WHEN a.Terminated='Y' THEN 'DELETED' ELSE 'NEW' END
, SeqNo= ROW_NUMBER() OVER (PARTITION BY a.CompanyID, a.LocationID, a.MeterNo ORDER BY (CASE WHEN a.Terminated='N' THEN GETDATE() ELSE a.EndDate END) DESC),
0 Wattage, a.PipeSize
FROM utl_m_wtr_meter a JOIN UTL_M_WTR_H_Rate b ON a.RateGroup=b.rategroup 
JOIN THD_M_GeneralInformation AS tmgi ON a.companyid=tmgi.CompanyID AND a.LocationID=tmgi.LocationID AND a.TenantID=tmgi.TenantID
WHERE a.companyid=@companyid and a.locationid=@locationid AND b.isactive=1 
AND a.UpdateDate>@LastSync 
AND @typeWTR=1        
UNION ALL
SELECT a.companyid, MeterNo,    
Awal1=cast(Beginning AS int), Akhir1=0, Awal2=0, Akhir2=0, Golongan=a.RateGroup, IDGrup='GAS', Flag='N', Urutan='', MeterNo1=MeterNo, a.TenantID, a.SuiteNo, a.MeterFactor,
LastUpdate=ISNULL((SELECT TOP 1 utec.UpdateDate FROM UTL_T_GAS_Consumption AS utec WHERE utec.CompanyID=a.CompanyID AND utec.LocationID=a.LocationID AND utec.MeterNo=a.MeterNo AND utec.Period<@ActivePeriodUTL ORDER BY utec.Period DESC),''), a.LocationID
, ActivePeriod=@ActivePeriodUTL, 
TenantName=CASE WHEN a.LocationID<>'L01' OR a.companyid='N00042032' OR tmgi.IsExhibition=1 THEN tmgi.TenantName ELSE tmgi.TradeName END, 
[Status]=CASE WHEN a.Terminated='Y' THEN 'DELETED' ELSE 'NEW' END
, SeqNo= ROW_NUMBER() OVER (PARTITION BY a.CompanyID, a.LocationID, a.MeterNo ORDER BY (CASE WHEN a.Terminated='N' THEN GETDATE() ELSE a.EndDate END) DESC),
0 Wattage, 0 PipeSize
FROM utl_m_gas_meter a JOIN UTL_M_GAS_Rate b ON a.RateGroup=b.rategroup  
JOIN THD_M_GeneralInformation AS tmgi ON a.companyid=tmgi.CompanyID AND a.LocationID=tmgi.LocationID AND a.TenantID=tmgi.TenantID
WHERE a.companyid=@companyid and a.locationid=@locationid AND b.isactive=1
AND a.UpdateDate>@LastSync 
AND @typeGAS=1        
) m

INSERT #tmpMeter
SELECT companyid, MeterNo,    
Awal1, Akhir1, Awal2, Akhir2, Golongan, IDGrup, Flag, Urutan, MeterNo1, TenantID, SuiteNo, MeterFactor,
LastUpdate, LocationID, ActivePeriod, TenantName, 
[Status]=CASE WHEN EXISTS (SELECT * FROM #tmpMeter_1 mm 
                           WHERE mm.companyid=m.companyid AND mm.locationid=m.locationid AND mm.MeterNo1=m.MeterNo1 AND mm.IDGrup=m.IDGrup)
         THEN 'UPDATED' ELSE m.[Status] END, FullDownload=0, Remark='', Wattage, PipeSize  
FROM #tmpMeter_1 m 
WHERE m.SeqNo=1 AND NOT EXISTS (SELECT * FROM #tmpMeter mm 
                                WHERE mm.companyid=m.companyid AND mm.LocationID=m.LocationID AND mm.MeterNo1=m.MeterNo1
								AND mm.IDGrup=m.IDGrup)


SELECT a.CompanyID, a.LocationID, a.MeterNo INTO #UTL_T_ELC_Consumption FROM UTL_T_ELC_Consumption a 
WHERE a.CompanyID=@companyid AND a.LocationID=@locationid AND a.Period=@ActivePeriodUTL AND @typeELC=1
SELECT a.CompanyID, a.LocationID, a.MeterNo INTO #UTL_T_WTR_Consumption FROM UTL_T_WTR_Consumption a 
WHERE a.CompanyID=@companyid AND a.LocationID=@locationid AND a.Period=@ActivePeriodUTL AND @typeWTR=1
SELECT a.CompanyID, a.LocationID, a.MeterNo INTO #UTL_T_GAS_Consumption FROM UTL_T_GAS_Consumption a 
WHERE a.CompanyID=@companyid AND a.LocationID=@locationid AND a.Period=@ActivePeriodUTL AND @typeGAS=1

SELECT a.CompanyID, a.LocationID, a.[Type], a.MeterNo INTO #UTL_T_Consumption_Delete FROM UTL_T_Consumption_Delete a 
WHERE a.CompanyID=@companyid AND a.LocationID=@locationid AND a.Period=@ActivePeriodUTL AND a.DeletedStatus='REOPENED' 

INSERT #tmpMeter
SELECT a.companyid, MeterNo, Awal1, Akhir1, Awal2, Akhir2, Golongan, IDGrup, Flag,
Urutan, MeterNo1, a.TenantID, a.SuiteNo, MeterFactor, LastUpdate,
a.LocationID, ActivePeriod=@ActivePeriodUTL,
TenantName=CASE WHEN a.LocationID<>'L01' OR a.companyid='N00042032' OR tmgi.IsExhibition=1 THEN tmgi.TenantName ELSE tmgi.TradeName END,   
[Status] ='REOPENED', FullDownload=0, Remark='', Wattage, PipeSize 
FROM
(   
SELECT a.companyid, MeterNo=RIGHT('0000000000'+a.MeterNo,10),    
Awal1=cast(a.Beginning1 AS int), Akhir1=0, Awal2=cast(a.Beginning2 AS INT), Akhir2=0, Golongan=a.RateGroup, IDGrup='ELC', Flag=WBP, Urutan=RIGHT('00000'+cast(ROW_NUMBER() OVER ( ORDER BY a.meterno) AS VARCHAR(5)),5), MeterNo1=a.MeterNo, a.TenantID, a.SuiteNo, a.MeterFactor,
LastUpdate=ISNULL((SELECT TOP 1 utec.UpdateDate FROM UTL_T_ELC_Consumption AS utec WHERE utec.CompanyID=a.CompanyID AND utec.LocationID=a.LocationID AND utec.MeterNo=a.MeterNo AND utec.Period<@ActivePeriodUTL ORDER BY utec.Period DESC),''), a.LocationID,
a.Wattage, 0 PipeSize
FROM utl_m_elc_meter a JOIN utl_m_elc_rate b ON a.rategroup=b.rategroup and b.isactive=1
JOIN #UTL_T_Consumption_Delete c ON c.CompanyID=a.CompanyID AND c.LocationID=a.LocationID AND c.MeterNo=a.MeterNo AND c.[Type]='ELC'
WHERE a.companyid=@companyid and a.locationid=@locationid AND a.Terminated='n'
AND NOT EXISTS (SELECT * FROM #UTL_T_ELC_Consumption aa WHERE aa.CompanyID=a.CompanyID AND aa.LocationID=a.LocationID AND aa.MeterNo=a.MeterNo)  
AND @typeELC=1
UNION ALL     
SELECT a.companyid, MeterNo=RIGHT('0000000000'+a.MeterNo,10),    
Awal1=cast(a.Beginning AS int), Akhir1=0, Awal2=0, Akhir2=0, Golongan=a.RateGroup, IDGrup='AIR', Flag='N', Urutan=RIGHT('00000'+cast(ROW_NUMBER() OVER ( ORDER BY a.meterno) AS VARCHAR(5)),5), MeterNo1=a.MeterNo, a.TenantID, a.SuiteNo, a.MeterFactor,
LastUpdate=ISNULL((SELECT TOP 1 utec.UpdateDate FROM UTL_T_WTR_Consumption AS utec WHERE utec.CompanyID=a.CompanyID AND utec.LocationID=a.LocationID AND utec.MeterNo=a.MeterNo AND utec.Period<@ActivePeriodUTL ORDER BY utec.Period DESC),''), a.LocationID,
0 Wattage, a.PipeSize
FROM utl_m_wtr_meter a JOIN UTL_M_WTR_H_Rate b ON a.RateGroup=b.rategroup AND b.isactive=1
JOIN #UTL_T_Consumption_Delete c ON c.CompanyID=a.CompanyID AND c.LocationID=a.LocationID AND c.MeterNo=a.MeterNo AND c.[Type]='AIR'
WHERE a.companyid=@companyid and a.locationid=@locationid AND a.Terminated='n'
AND NOT EXISTS (SELECT * FROM #UTL_T_WTR_Consumption aa WHERE aa.CompanyID=a.CompanyID AND aa.LocationID=a.LocationID AND aa.MeterNo=a.MeterNo)  
AND @typeWTR=1        
UNION ALL    
SELECT a.companyid, MeterNo=RIGHT('0000000000'+a.MeterNo,10),    
Awal1=cast(Beginning AS int), Akhir1=0, Awal2=0, Akhir2=0, Golongan=a.RateGroup, IDGrup='GAS', Flag='N', Urutan=RIGHT('00000'+cast(ROW_NUMBER() OVER ( ORDER BY a.meterno) AS VARCHAR(5)),5), MeterNo1=a.MeterNo, a.TenantID, a.SuiteNo, a.MeterFactor,
LastUpdate=ISNULL((SELECT TOP 1 utec.UpdateDate FROM UTL_T_GAS_Consumption AS utec WHERE utec.CompanyID=a.CompanyID AND utec.LocationID=a.LocationID AND utec.MeterNo=a.MeterNo AND utec.Period<@ActivePeriodUTL ORDER BY utec.Period DESC),''), a.LocationID,
0 Wattage, 0 PipeSize
FROM utl_m_gas_meter a JOIN UTL_M_GAS_Rate b ON a.RateGroup=b.rategroup AND b.isactive=1
JOIN #UTL_T_Consumption_Delete c ON c.CompanyID=a.CompanyID AND c.LocationID=a.LocationID AND c.MeterNo=a.MeterNo AND c.[Type]='GAS'
WHERE a.companyid=@companyid and a.locationid=@locationid AND a.Terminated='n'
AND NOT EXISTS (SELECT * FROM #UTL_T_GAS_Consumption aa WHERE aa.CompanyID=a.CompanyID AND aa.LocationID=a.LocationID AND aa.MeterNo=a.MeterNo)
AND @typeGAS=1        
) a JOIN THD_M_GeneralInformation AS tmgi ON a.companyid=tmgi.CompanyID AND a.LocationID=tmgi.LocationID AND a.TenantID=tmgi.TenantID
WHERE 
NOT EXISTS (SELECT * FROM #tmpMeter mm 
            WHERE mm.companyid=a.companyid AND mm.LocationID=a.LocationID AND mm.MeterNo1=a.MeterNo1
			AND mm.IDGrup=a.IDGrup)
			
DROP TABLE #UTL_T_ELC_Consumption
DROP TABLE #UTL_T_WTR_Consumption
DROP TABLE #UTL_T_GAS_Consumption
DROP TABLE #UTL_T_Consumption_Delete

DROP TABLE #tmpMeter_1
END

SELECT * FROM #tmpMeter a
ORDER BY IDGrup, MeterNo

DROP TABLE #tmpMeter 
