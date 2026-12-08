CREATE PROCEDURE [dbo].[spUTL_T_Utilities_Update] 
--DECLARE
@p_Tipe VARCHAR(2)='',
@p_CompanyID VARCHAR(30)='',
@p_LocationID VARCHAR(20)='',
@p_IncomeCode VARCHAR(3)='',
@p_SendNo VARCHAR(10)='',
@p_KeyHD INT = 0,

@p_S_ParamField VARCHAR(8000)='', -- [PCM02]|1;;;;
@p_S_ParamOrder VARCHAR(8000)='', -- MeterNo|ASC;|;|
@p_S_FolderPDF VARCHAR(5000)='',  -- C:\Visual Basic\WORK\EPDF\

@p_AV_UserType VARCHAR(50)='',
@p_AV_StatusApproval VARCHAR(1)='',	-- 1:O/S, 2:Approved, 3:Reject
@p_AV_IsApproved BIT = 0,
@p_AV_UrlBase VARCHAR(5000) = '',
@p_AV_UrlWebFolder VARCHAR(5000) = '',
@p_AV_Remark VARCHAR(8000) = '',
@p_AV_Path_FolderAttachments VARCHAR(5000)='',
@p_AV_IsUpdate BIT = 1,
@p_AppID VARCHAR(10)='UTL1',

@p_UpdateUser VARCHAR(20)='',
@p_rsl VARCHAR(MAX) = '' OUT,
@p_dt AS [Type_Tbl_C5] READONLY,	-- C1 TenantID, C2 MeterNo, C3 Amount, C4 BillNo, C5 SuiteNo 

@p_IsBeginTrans BIT = 0

AS

SET NOCOUNT ON
SET XACT_ABORT ON

DECLARE @TransName VARCHAR(50)
SET @TransName = 'UTL_T_Utilities_Update'
/*
BEGIN TRAN
--rollback
*/
IF @p_IsBeginTrans = 1
BEGIN
	BEGIN TRANSACTION @TransName
END

DECLARE @V_SQL NVARCHAR(MAX)=''
DECLARE @V_ErrMsg VARCHAR(2000) = '', @V_FinalApproved VARCHAR(1)=''
DECLARE @m_Constanta VARCHAR(50)
DECLARE @tbl_tmp1 TABLE (ID VARCHAR(10), SeqNo INT)
DECLARE @V_Str2 VARCHAR(20) = '[ASP]'
--DECLARE @V_LocationKL VARCHAR(10)=ISNULL((SELECT [Description] FROM syswebcommonvalue WHERE commongroup = 'klid' AND IsDelete=0),'')
DECLARE @V_keyHD INT = 0, @V_SendDate SMALLDATETIME, @V_ARBillNo VARCHAR(10)=''
DECLARE @V_LastStatusTransDate VARCHAR(200)
DECLARE @m_TblCons VARCHAR(100), @V_Vat MONEY
SET @m_TblCons=CASE WHEN @p_IncomeCode='elc' THEN 'UTL_T_ELC_Consumption' WHEN @p_IncomeCode IN ('AIR','WTR') THEN 'UTL_T_WTR_Consumption' ELSE 'UTL_T_GAS_Consumption' END
DECLARE @V_TenantID VARCHAR(10), @v_Amount MONEY, @v_billno VARCHAR(10), @v_currencyid VARCHAR(10), @v_billdate SMALLDATETIME, @v_desc2 VARCHAR(100), @v_suitenolist VARCHAR(8000), @v_arbilldate SMALLDATETIME
DECLARE @v_rsl VARCHAR(MAX)='1'


DECLARE @start_time datetime, @end_time datetime;

IF @p_Tipe='1'
BEGIN
	SET @V_LastStatusTransDate = CONVERT(VARCHAR, GETDATE(), 25)
	IF @p_AV_UserType = 'USER'
	BEGIN
		DECLARE @v_dt AS [Type_Tbl_C5] 
		--Validasi
		--- dummy data for testing
		
		--SELECT * FROM @p_dt
		IF @p_IncomeCode<>'TLC'
		BEGIN
			SET @V_SQL=
			'SELECT TenantID, MeterNo, CONVERT(VARCHAR,TotalAmount,1), ISNULL(a.BillNo,''''), a.SuiteNo '+
			'FROM '+@m_TblCons+' a WHERE a.CompanyID='''+@p_CompanyID+''' AND a.[Status]=0 AND a.PrintCode=1 AND a.LocationID='''+@p_LocationID+''''
			INSERT @v_dt (C1, C2, C3, C4, C5)
			SELECT * FROM @p_dt
			--EXEC(@V_SQL)
		END
		ELSE
		BEGIN
			INSERT @v_dt (C1, C2, C3, C4, C5)
			SELECT h.TenantID, d.PhoneNo, CONVERT(VARCHAR,(d.SubTotal+d.BeaAdmin),1), h.BillNo, ''
			FROM AR_T_D_Billing_Phone d JOIN AR_T_H_Billing h ON h.KeyHD = d.KeyHD  
			WHERE h.SendNo='' AND h.Flag='t' AND h.CompanyID=@p_CompanyID AND h.LocationID=@p_LocationID 
			AND NOT EXISTS (SELECT * FROM PIP_T_H_Billing hh WHERE hh.CompanyID=h.CompanyID AND hh.LocationID=h.LocationID AND hh.Flag=h.Flag AND hh.ARBillNo=h.BillNo AND hh.isSendUser=1)
			--AND NOT EXISTS (SELECT * FROM SysWebCommonValue AS swcv CROSS APPLY dbo.SplitStringConvertToTable(swcv.[Description],';') aa
			--				WHERE swcv.CommonGroup='SendUTLNotBilled' AND swcv.AppID='utl' AND swcv.IsDelete=0
			--				AND swcv.ID=h.CompanyID+h.LocationID+'tlc' AND aa.val=h.TenantID)  
			  
		END
		---
		--IF (SELECT COUNT(*) FROM @v_dt)=0
		--	SET @V_ErrMsg = 'Please select any items to send.'
		
		SET @start_time = GETDATE();
		IF @V_ErrMsg = ''
		BEGIN
			
			--IF (@p_IncomeCode='tlc' AND EXISTS (SELECT * FROM PIP_T_H_Billing a, @v_dt B WHERE a.CompanyID=@p_CompanyID AND a.LocationID=@p_LocationID AND a.Flag='t'  
			--AND a.TenantID=b.C1 AND a.ARBillNo=b.C4))
			IF (@p_IncomeCode='elc' AND NOT EXISTS (SELECT * FROM UTL_T_ELC_Consumption a JOIN @v_dt B ON a.CompanyID=@p_CompanyID AND a.LocationID=@p_LocationID  
			AND a.TenantID=b.C1 AND a.MeterNo=b.C2 AND a.[Status]=0))
			OR (@p_IncomeCode='gas' AND NOT EXISTS (SELECT * FROM UTL_T_GAS_Consumption a JOIN @v_dt B ON a.CompanyID=@p_CompanyID AND a.LocationID=@p_LocationID  
			AND a.TenantID=b.C1 AND a.MeterNo=b.C2 AND a.[Status]=0))
			OR (@p_IncomeCode='air' AND NOT EXISTS (SELECT * FROM UTL_T_WTR_Consumption a JOIN @v_dt B ON a.CompanyID=@p_CompanyID AND a.LocationID=@p_LocationID
			AND a.TenantID=b.C1 AND a.MeterNo=b.C2 AND a.[Status]=0))
				SET @p_sendNo=''
			ELSE
			BEGIN
				SET @m_Constanta='SNDBIR'+@p_CompanyID+@p_LocationID
				INSERT @tbl_tmp1
				EXECUTE sp_GetGenerateAutoNumID 'utl',@m_Constanta,1
				SELECT @p_sendNo=ID FROM @tbl_tmp1
			END
			--PRINT @p_SendNo
			DECLARE @V_MeterNo VARCHAR(50)
			IF @p_sendNo<>''
			BEGIN
				DECLARE @V_ActivePeriod SMALLDATETIME = (SELECT map.ActivePeriod FROM M_Active_Period AS map WHERE map.AutoNum='UTL'+@p_CompanyID+@p_LocationID)
				SET @v_keyhd=ISNULL((SELECT MAX(a.KeyHD) FROM PIP_T_H_Billing a),0)
				SET @v_currencyid=ISNULL((SELECT aa.HomeCurrencyID
											FROM SysWebLocation aa WHERE aa.CompanyID=@p_CompanyID AND aa.LocationID=@p_LocationID
										),'')
	
				SET @v_vat=ISNULL((SELECT a.VAT FROM THD_M_H_Income a WHERE a.IncomeCode=@p_IncomeCode),0)
        		SET @v_billdate=@V_ActivePeriod
				SET @m_Constanta='PIPBIR'+@p_CompanyID+@p_LocationID
				IF @p_IncomeCode='tlc'
				BEGIN
					SELECT BB.C1 TenantID, SUM(CAST(BB.C3 AS MONEY)) TotalAmount, BB.C4 ARBillNo
					INTO #tamp_sumtlc 
					FROM @v_dt BB GROUP BY BB.C1, BB.C4
					
					UPDATE A SET A.SendNo=@p_sendNo, A.isSendUser=1, A.SendUser=@p_UpdateUser, A.SendDate=@V_LastStatusTransDate, 
					a.UpdateUser=@p_UpdateUser, a.UpdateDate=@V_LastStatusTransDate, A.TotalAmount=BB.TotalAmount
					FROM PIP_T_H_Billing A
					JOIN #tamp_sumtlc BB ON BB.TenantID=A.TenantID AND A.ARBillNo=BB.ARBillNo
					WHERE A.Flag='t' AND a.CompanyID=@p_CompanyID AND a.LocationID=@p_LocationID 
					AND EXISTS (SELECT * FROM @v_dt B WHERE a.TenantID=b.C1 AND a.ARBillNo=b.C4)
					UPDATE AA SET AA.Outstanding=BB.TotalAmount, AA.Amount=BB.TotalAmount
					FROM PIP_T_H_Billing A JOIN PIP_T_D_Billing AA ON AA.KeyHD = A.KeyHD
					JOIN #tamp_sumtlc BB ON BB.TenantID=A.TenantID AND A.ARBillNo=BB.ARBillNo
					WHERE A.Flag='t' AND a.CompanyID=@p_CompanyID AND a.LocationID=@p_LocationID 
					AND EXISTS (SELECT * FROM @v_dt B WHERE a.TenantID=b.C1 AND a.ARBillNo=b.C4)


					CREATE TABLE #tmpConsumption_2 (TenantID VARCHAR(10), BillNo VARCHAR(10), ARBillNo VARCHAR(10), TotalAmount MONEY, [Description2] VARCHAR(100))
					DECLARE tamp_1 CURSOR FOR 
					SELECT a.TenantID, a.TotalAmount, a.ARBillNo, DD.Description2
					FROM #tamp_sumtlc A JOIN AR_T_D_Billing DD JOIN AR_T_H_Billing HH ON HH.KeyHD = DD.KeyHD ON HH.CompanyID=@p_CompanyID AND HH.LocationID=@p_LocationID
					AND hh.Flag='T' AND HH.BillNo=A.ARBillNo 
					WHERE NOT EXISTS (SELECT * FROM PIP_T_H_Billing AB WHERE AB.CompanyID=@p_CompanyID AND AB.LocationID=@p_LocationID AND AB.ARBillNo=a.ARBillNo AND AB.TenantID=a.TenantID)
					AND NOT EXISTS (SELECT * FROM SysWebCommonValue AS swcv CROSS APPLY dbo.SplitStringConvertToTable(swcv.[Description],';') aa
									WHERE swcv.CommonGroup='SendUTLNotBilled' AND swcv.AppID='utl' AND swcv.IsDelete=0
									AND swcv.ID=@p_CompanyID+@p_LocationID+@p_IncomeCode AND aa.val=a.TenantID )
					OPEN tamp_1
					FETCH NEXT FROM tamp_1 INTO @V_TenantID, @v_Amount, @V_ARBillNo,@v_desc2
					WHILE @@FETCH_STATUS=0
					BEGIN
						DELETE @tbl_tmp1
						INSERT @tbl_tmp1
						EXECUTE sp_GetGenerateAutoNumID 'utl',@m_Constanta,1
						SELECT @v_billno=ID FROM @tbl_tmp1
						INSERT #tmpConsumption_2 VALUES (@V_TenantID, @v_billno, @V_ARBillNo,@v_Amount,@v_desc2)
						FETCH NEXT FROM tamp_1 INTO @V_TenantID, @v_Amount, @V_ARBillNo,@v_desc2
					END
					CLOSE tamp_1
					DEALLOCATE tamp_1
					
					--SELECT * FROM #tmpConsumption_2
					-- SELECT * FROM PIP_T_H_Billing WHERE CompanyID='i00020022' AND flag='t' and tenantid='mip07'
					-- rollback
					
					INSERT INTO PIP_T_H_Billing
					(KeyHD,CompanyID,LocationID,BillNo,BillDate,JONo,StatusJob, isSendUser , SendUser, SendDate,TenantID,SuiteNo,
					isGMApproved,GMApprovedUser,GMApprovedDate,GMApprovedReason,CurrencyID,TotalAmount,isActive,EntryUser,EntryDate,UpdateUser,UpdateDate,ARBillNo,
					isDHApproved,DHApprovedUser,DHApprovedDate,DHApprovedReason,Flag,SendNo)
					SELECT ROW_NUMBER() OVER (ORDER BY A.BillNo)+@V_keyHD, @p_CompanyID, @p_LocationID, A.BillNo, @v_billdate,'','',1,@p_UpdateUser,@V_LastStatusTransDate,A.TenantID,'',
					0,'','','',@v_currencyid,A.TotalAmount,1,@p_UpdateUser,@V_LastStatusTransDate,@p_UpdateUser,@V_LastStatusTransDate,A.ARBillNo,0,'','','','T',@p_SendNo
					FROM #tmpConsumption_2 A 
					INSERT INTO PIP_T_D_Billing
					(KeyHD,SeqNo,JobCode,KeyHDQT,SeqNoQT,IncomeCode,Amount,VAT,EntryUser,EntryDate,UpdateUser,UpdateDate,Outstanding,
					SuiteNo,Freq,FreqDesc,Quantity,QuantityDesc,Price,Rate,PeriodeFrom,PeriodeThru,Description1,DEScription2,Description3)
					SELECT ROW_NUMBER() OVER (ORDER BY A.BillNo)+@V_keyHD,1,'',0,0,@p_IncomeCode,A.TotalAmount, @v_vat
					,@p_UpdateUser,@V_LastStatusTransDate,@p_UpdateUser,@V_LastStatusTransDate,A.TotalAmount,
					'',0,'',0,'',0,0,'','','TELEPHONE CHARGES', @v_desc2,''
					FROM #tmpConsumption_2 A 
					
					UPDATE A SET UpdateUser = @p_UpdateUser, UpdateDate = @V_LastStatusTransDate, A.Cancel = 'Y'
					FROM AR_T_H_Billing A 
					JOIN PIP_T_H_Billing AA ON AA.CompanyID = A.CompanyID AND AA.LocationID = A.LocationID AND AA.ARBillNo=A.BillNo 
					WHERE a.CompanyID=@p_CompanyID AND a.LocationID=@p_LocationID AND AA.isSendUser=0 AND AA.isActive=1 AND a.Flag='t'
					AND NOT EXISTS 
					(
						SELECT * FROM #tamp_sumtlc B 
						WHERE a.BillNo=B.ARBillNo AND a.TenantID=b.TenantID 
					)
					UPDATE A SET UpdateUser = @p_UpdateUser, UpdateDate = @V_LastStatusTransDate, A.isActive=0
					FROM PIP_T_H_Billing A 
					WHERE a.CompanyID=@p_CompanyID AND a.LocationID=@p_LocationID AND A.isSendUser=0 AND A.isActive=1 AND a.Flag='t'
					AND NOT EXISTS 
					(
						SELECT * FROM #tamp_sumtlc B 
						WHERE a.ARBillNo=B.ARBillNo AND a.TenantID=b.TenantID 
					)
					
					DROP TABLE #tamp_sumtlc 
					DROP TABLE #tmpConsumption_2
				END
				ELSE
				BEGIN
					DECLARE @m_BillName VARCHAR(50) 
					SET @m_BillName=CASE WHEN @p_IncomeCode='elc' THEN 'ELECTRICITY' WHEN @p_IncomeCode IN ('AIR','WTR') THEN 'WATER' ELSE 'GAS' END
					DECLARE @v_qry VARCHAR(8000)
        			SET @v_desc2='FOR THE MONTH OF '+upper(DATENAME(MONTH,@V_ActivePeriod))+' '+CAST(YEAR(@V_ActivePeriod) AS VARCHAR)
        			
					CREATE TABLE #tmpConsumption (TenantID VARCHAR(10), BillNo VARCHAR(10), SendNo VARCHAR(10), CompanyID VARCHAR(10), LocationID VARCHAR(3), IsBilled BIT, TotalAmount MONEY, SuiteNoList VARCHAR(8000), IsNewBilled BIT)
					DECLARE tamp CURSOR FOR 
					SELECT C1 TenantID, SUM(CAST(C3 AS MONEY)) Amount,
					SuiteNoList=STUFF((SELECT DISTINCT ','+aa.C5 FROM @v_dt aa WHERE aa.C1=a.C1 FOR XML PATH ('')),1,1,''), BillNo=C4  
					FROM @v_dt a --WHERE a.C1='ACS01' 
					GROUP BY a.C1, a.C4 --HAVING SUM(CAST(C3 AS MONEY))<>0 
					OPEN tamp
					FETCH NEXT FROM tamp INTO @V_TenantID, @v_Amount, @v_suitenolist, @v_billno
					WHILE @@FETCH_STATUS=0
					BEGIN
						DECLARE @V_billed BIT = 0 
						DECLARE @v_isnewbilled BIT
						IF EXISTS (SELECT * FROM SysWebCommonValue AS swcv CROSS APPLY dbo.SplitStringConvertToTable(swcv.[Description],';') aa
									WHERE swcv.CommonGroup='SendUTLNotBilled' AND swcv.AppID='utl' AND swcv.IsDelete=0 
									AND swcv.ID=@p_CompanyID+@p_LocationID+@p_IncomeCode AND aa.val=@V_TenantID )
						BEGIN
							SET @v_isnewbilled=CASE WHEN @v_billno<>'' THEN 0 ELSE 1 END
							SET @v_billno=''
						END
						ELSE
						BEGIN
							IF @v_billno=''
							BEGIN
								DELETE @tbl_tmp1
								INSERT @tbl_tmp1
								EXECUTE sp_GetGenerateAutoNumID 'utl',@m_Constanta,1
								SELECT @v_billno=ID FROM @tbl_tmp1
								SET @v_isnewbilled=1
							END
							ELSE 
								SET @v_isnewbilled=0
							SET @V_billed=1
						END
						INSERT #tmpConsumption VALUES (@V_TenantID, CASE WHEN @v_Amount<>0 THEN @v_billno ELSE '' END, @p_sendNo, @p_CompanyID, @p_LocationID, @V_billed, @v_Amount,@v_suitenolist,@v_isnewbilled)
						FETCH NEXT FROM tamp INTO @V_TenantID, @v_Amount, @v_suitenolist, @v_billno
					END
					CLOSE tamp
					DEALLOCATE tamp
					
					CREATE TABLE #v_Dt (MeterNo VARCHAR(50), TenantID VARCHAR(10))
					INSERT INTO #v_Dt SELECT C2, C1 FROM @v_dt
					SET @v_qry='UPDATE A SET A.BillNo=B.BillNo, A.[Status]=1, A.[PrintCode]=1, A.SendNo=B.SendNo, A.UpdateUser='''+@p_UpdateUser+''',A.UpdateDate='''+@V_LastStatusTransDate+'''' +
					' FROM '+@m_TblCons+' A JOIN #tmpConsumption B ON A.CompanyID=B.CompanyID AND A.LocationID=B.LocationID AND A.TenantID=B.TenantID '
					+'WHERE A.CompanyID='''+@p_CompanyID+''' AND A.LocationID='''+@p_LocationID+''' AND A.[Status]=0 AND EXISTS (SELECT * FROM #v_Dt dt WHERE dt.TenantID=A.TenantID AND dt.MeterNo=A.MeterNo)'
					EXEC(@v_qry)
					DROP TABLE #v_dt
					
					INSERT INTO PIP_T_H_Billing
					(KeyHD,CompanyID,LocationID,BillNo,BillDate,JONo,StatusJob, isSendUser , SendUser, SendDate,TenantID,SuiteNo,
					isGMApproved,GMApprovedUser,GMApprovedDate,GMApprovedReason,CurrencyID,TotalAmount,isActive,EntryUser,EntryDate,UpdateUser,UpdateDate,ARBillNo,
					isDHApproved,DHApprovedUser,DHApprovedDate,DHApprovedReason,Flag,SendNo)
					SELECT ROW_NUMBER() OVER (ORDER BY A.BillNo)+@V_keyHD, A.CompanyID, A.LocationID, A.BillNo, @v_billdate,'','',1,@p_UpdateUser,@V_LastStatusTransDate,A.TenantID,'',
					0,'','','',@v_currencyid,A.TotalAmount,1,@p_UpdateUser,@V_LastStatusTransDate,@p_UpdateUser,@V_LastStatusTransDate,'',0,'','','','U',A.SendNo
					FROM #tmpConsumption A WHERE A.IsBilled=1 AND A.TotalAmount<>0 AND a.IsNewBilled=1
					INSERT INTO PIP_T_D_Billing
					(KeyHD,SeqNo,JobCode,KeyHDQT,SeqNoQT,IncomeCode,Amount,VAT,EntryUser,EntryDate,UpdateUser,UpdateDate,Outstanding,
					SuiteNo,Freq,FreqDesc,Quantity,QuantityDesc,Price,Rate,PeriodeFrom,PeriodeThru,Description1,Description2,Description3)
					SELECT ROW_NUMBER() OVER (ORDER BY A.BillNo)+@V_keyHD,1,'',0,0,@p_IncomeCode,A.TotalAmount, @v_vat
					,@p_UpdateUser,@V_LastStatusTransDate,@p_UpdateUser,@V_LastStatusTransDate,A.TotalAmount,
					LEFT(A.SuiteNoList,50),0,'',0,'',0,0,'','',@m_BillName+' CHARGES', @v_desc2,''
					FROM #tmpConsumption A WHERE A.IsBilled=1 AND A.TotalAmount<>0 AND a.IsNewBilled=1
					UPDATE A SET A.SendNo=B.SendNo
					FROM PIP_T_H_Billing A JOIN #tmpConsumption B ON B.CompanyID = A.CompanyID AND B.LocationID = A.LocationID AND B.BillNo = A.BillNo 
					WHERE b.IsNewBilled=0
					
					DROP TABLE #tmpConsumption
					-- rollback
/*
SELECT * FROM pip_t_d_billing d, pip_t_h_billing h WHERE SendNo='2025030002' AND d.KeyHD=h.KeyHD ORDER BY d.KeyHD
SELECT * FROM UTL_T_ELC_Consumption a WHERE Period='2025-03-31' AND a.SendNo='2025030002'
 */					
					
				END 
	
			END

		END
		SET @p_KeyHD=ISNULL((SELECT TOP 1 keyhd FROM PIP_T_H_Billing 
		                     WHERE CompanyID=@p_CompanyID AND LocationID=@p_LocationID 
		                     AND SendNo=@p_sendNo ORDER BY KeyHD),0)
		SET @V_SEndDate=@V_LastStatusTransDate   

		SET @end_time = GETDATE();
		--PRINT DATEDIFF(ms, @start_time, @end_time)/1000.0
		     
	END
	
	SET @start_time = GETDATE();
	--IF @p_IncomeCode<>'TLC'	-- selain tlc
	BEGIN

		DECLARE @V_UserType_SeqNo TINYINT
		DECLARE @V_WF_SeqNo_Min TINYINT
		DECLARE @V_WF_SeqNo_Max TINYINT
		DECLARE @V_WF_SeqNo_Active_Max TINYINT
 
 		SELECT 
		h.*,
		ISNULL(swc.CompanyName, '') AS CompanyName, 
		ISNULL(swl.LocationName, '') AS LocationName
		INTO #AV_PIP_T_H_SII_tmp 
		FROM PIP_T_H_Billing h  
		LEFT JOIN SysWebCompany swc ON swc.CompanyID = h.CompanyID
		LEFT JOIN SysWebLocation swl ON swl.CompanyID = h.CompanyID AND swl.LocationID = h.LocationID
		WHERE h.KeyHD = @p_KeyHD
		
		SELECT @p_IncomeCode=IncomeCode FROM PIP_T_D_Billing WHERE KeyHD=@p_KeyHD
		SELECT @v_billno=billno, @v_billdate=billdate,@p_sendNo=sendno FROM #AV_PIP_T_H_SII_tmp 

		SELECT 
		x.*,
		CAST('' AS VARCHAR(10)) AS TipeEmail,
		CAST(0 AS BIT) AS IsUpdate, 
		ISNULL(swl.LocationName, '') AS LocationName,
		@p_SendNo SendNo,
		@v_billno BillNo,
		@v_billdate BillDate
		INTO #F_SII_M_WorkFlow_tmp
		FROM [dbo].[F_UTL_M_WorkFlow] 
		(
			@p_AppID,
			'1',
			(SELECT h.KeyHD FROM #AV_PIP_T_H_SII_tmp h), 
			(SELECT h.UpdateUser FROM #AV_PIP_T_H_SII_tmp h), 
			'1',
			3
		) x
		LEFT JOIN SysWebLocation swl ON swl.CompanyID = x.CompanyID AND swl.LocationID = x.LocationID

		SELECT 
		@V_WF_SeqNo_Min = MIN(wf.SeqNo),
		@V_WF_SeqNo_Max = MAX(wf.SeqNo)
		FROM #F_SII_M_WorkFlow_tmp wf

		SELECT 
		@V_WF_SeqNo_Active_Max = MAX(wf.SeqNo)
		FROM #F_SII_M_WorkFlow_tmp wf
		WHERE wf.IsActiveC = 1

		SET @V_UserType_SeqNo = (SELECT wf.SeqNo FROM #F_SII_M_WorkFlow_tmp wf WHERE wf.UserType = @p_AV_UserType)
		
		IF @p_AV_IsApproved = 1
		BEGIN
			IF @V_UserType_SeqNo = @V_WF_SeqNo_Active_Max
			BEGIN
				UPDATE wf SET 
				wf.IsUpdate = 1 
				FROM #F_SII_M_WorkFlow_tmp wf
				WHERE wf.SeqNo >= @V_UserType_SeqNo
		
				UPDATE wf SET 
				wf.TipeEmail = 'N' 
				FROM #F_SII_M_WorkFlow_tmp wf
				WHERE wf.IsActiveC = 1 
				AND wf.SeqNo < @V_UserType_SeqNo
			END
			ELSE
			BEGIN
				DECLARE @V_WF_Next_UserType_SeqNo TINYINT
				SET @V_WF_Next_UserType_SeqNo = (
													SELECT MIN(wf.SeqNo) 
													FROM #F_SII_M_WorkFlow_tmp wf 
													WHERE wf.SeqNo > @V_UserType_SeqNo
													AND wf.IsActiveC = 1
												)
		
				UPDATE wf SET 
				wf.IsUpdate = 1 
				FROM #F_SII_M_WorkFlow_tmp wf
				WHERE wf.SeqNo >= @V_UserType_SeqNo
				AND wf.SeqNo < @V_WF_Next_UserType_SeqNo
		
				UPDATE wf SET 
				wf.TipeEmail = (CASE WHEN wf.SeqNo = @V_WF_Next_UserType_SeqNo THEN 'R' ELSE 'N' END) 
				FROM #F_SII_M_WorkFlow_tmp wf
				WHERE wf.IsActiveC = 1 
				AND wf.SeqNo <= @V_WF_Next_UserType_SeqNo
				AND wf.SeqNo <> @V_UserType_SeqNo	
			END
		END 
		ELSE
		BEGIN
			UPDATE wf SET 
			wf.IsUpdate = 1 
			FROM #F_SII_M_WorkFlow_tmp wf
			WHERE wf.SeqNo <= (CASE 
									WHEN @V_UserType_SeqNo <> @V_WF_SeqNo_Active_Max THEN 
										@V_UserType_SeqNo 
									ELSE 
										wf.SeqNo			 
							   END)
	
			UPDATE wf SET 
			wf.TipeEmail = 'N' 
			FROM #F_SII_M_WorkFlow_tmp wf
			WHERE wf.IsActiveC = 1 
			AND wf.SeqNo < @V_UserType_SeqNo
		END
		
		--- final notif to AR
		INSERT #F_SII_M_WorkFlow_tmp
		SELECT a.CompanyID, a.LocationID, 1, 'AR', 'AR', 'Notif to AR', '' AS MenuID, aa.[Description] AS ListEmployeeID, 1 AS IsActiveC,
		'N' AS TipeEmail, 0 AS IsUpdate, LocationName, SendNo, BillNo, BillDate
		FROM #F_SII_M_WorkFlow_tmp a 
		JOIN SysWebCommonValue aa ON aa.AppID=@p_AppID AND aa.ID=a.CompanyID+a.LocationID AND aa.IsDelete=0 AND aa.CommonGroup='EmailNotifUtilitiesFinalApproval'
		WHERE a.SeqNo=10 AND @V_UserType_SeqNo = @V_WF_SeqNo_Active_Max AND @p_AV_IsApproved=1

		--Update 
		BEGIN
			DECLARE @V_Description_LST VARCHAR(8000)
			SET @V_Description_LST = ISNULL(
									 (
							 			SELECT
										'Utilities ('+@p_IncomeCode+') has been ' + 
										(CASE
											WHEN @p_AV_IsApproved = 1 THEN
												(CASE 
													WHEN wf.UserType = 'USER' THEN 
														'Sent ' 
													ELSE 
														'Approved By '  + wf.[Description2]  
												END) 
												+
												(CASE WHEN @V_UserType_SeqNo = @V_WF_SeqNo_Active_Max THEN ' (Final)' ELSE '' END)
											ELSE
												'Rejected By ' + wf.[Description2]
										END) 
										FROM #F_SII_M_WorkFlow_tmp wf
										WHERE wf.UserType = @p_AV_UserType
									 ) 
									 , '')
								 
			IF @p_AV_IsUpdate = 1
			BEGIN
				DECLARE @V_LastStatusTransaction VARCHAR(8000)
				SET @V_LastStatusTransaction = ISNULL(
											   (
									   				(CASE
														WHEN @p_AV_IsApproved = 1 THEN
															(CASE 
																WHEN @V_UserType_SeqNo = @V_WF_SeqNo_Active_Max THEN
																	@V_Description_LST
																ELSE
																	(
																		SELECT 
																		'Pending at ' + wf.[Description2] 
																		FROM #F_SII_M_WorkFlow_tmp wf
																		WHERE wf.TipeEmail = 'R'
																	)
															END) 
														ELSE 
															(
																SELECT 
																'Pending at ' + wf.[Description2] 
																FROM #F_SII_M_WorkFlow_tmp wf
																WHERE wf.SeqNo = @V_WF_SeqNo_Min
															)
													END) 
											   )
											   , '')
		
				SET @p_AV_Remark = REPLACE(@p_AV_Remark, '''', '')
		
				SET @V_SQL = ''
				SET @V_SQL = @V_SQL + 'UPDATE h SET '
				IF @p_AV_IsApproved = 1
				BEGIN
					SET @V_SQL = @V_SQL + ISNULL(
											( 
												SELECT
												(CASE 
													WHEN wf.IsActiveC = 1 THEN
														(CASE 
															WHEN wf.UserType = 'USER' THEN 
																'h.IsSendUser = ' + CAST(@p_AV_IsApproved AS VARCHAR) + ', ' +
																'h.SendUser = ''' + @p_UpdateUser + ''', ' +
																'h.SendDate = ''' + @V_LastStatusTransDate + ''', '
															ELSE
																'h.Is'+wf.UserType+'Approved = ' + CAST(@p_AV_IsApproved AS VARCHAR) + ', ' +
																'h.'+wf.UserType+'ApprovedUser = ''' + @p_UpdateUser + ''', ' +
																'h.'+wf.UserType+'ApprovedDate = ''' + @V_LastStatusTransDate + ''', ' +
																'h.'+wf.UserType+'ApprovedReason = ''' + @p_AV_Remark + ''', ' 
														END)
													ELSE
														(CASE 
															WHEN wf.UserType = 'USER' THEN 
																'h.IsSendUser = ' + CAST(@p_AV_IsApproved AS VARCHAR) + ', '
															ELSE
																'h.Is'+wf.UserType+'Approved = ' + CAST(@p_AV_IsApproved AS VARCHAR) + ', '
														END)
												END)
												FROM #F_SII_M_WorkFlow_tmp wf
												WHERE wf.IsUpdate = 1
												FOR XML PATH('')
											)
											, '')
				END 
				ELSE IF @p_AV_IsApproved = 0
				BEGIN
					SET @V_SQL = @V_SQL + ISNULL(
											( 
												SELECT
												(CASE 
													WHEN wf.UserType = @p_AV_UserType THEN 
														(CASE 
															WHEN wf.UserType = 'USER' THEN 
																'h.IsSendUser = ' + CAST(@p_AV_IsApproved AS VARCHAR) + ', ' +
																'h.SendUser = ''' + @p_UpdateUser + ''', ' +
																'h.SendDate = ''' + @V_LastStatusTransDate + ''', '
															ELSE
																'h.Is'+wf.UserType+'Approved = ' + CAST(@p_AV_IsApproved AS VARCHAR) + ', ' +
																'h.'+wf.UserType+'ApprovedUser = ''' + @p_UpdateUser + ''', ' +
																'h.'+wf.UserType+'ApprovedDate = ''' + @V_LastStatusTransDate + ''', ' +
																'h.'+wf.UserType+'ApprovedReason = ''' + @p_AV_Remark + ''', '
														END)
													ELSE
														(CASE 
															WHEN wf.UserType = 'USER' THEN 
																'h.IsSendUser = ' + CAST(@p_AV_IsApproved AS VARCHAR) + ', '
															ELSE
																'h.Is'+wf.UserType+'Approved = ' + CAST(@p_AV_IsApproved AS VARCHAR) + ', '
														END)
												END)
												FROM #F_SII_M_WorkFlow_tmp wf
												WHERE wf.IsUpdate = 1
												FOR XML PATH('')
											)
											, '')
				END
		
				SET @V_SQL = @V_SQL + 'h.UpdateDate = ''' + @V_LastStatusTransDate + ''' '
				SET @V_SQL = @V_SQL + 'FROM PIP_T_H_Billing h JOIN PIP_T_H_Billing hh ON h.CompanyID=hh.CompanyID AND h.LocationID=hh.LocationID AND h.SendNo=hh.SendNo '
				SET @V_SQL = @V_SQL + 'WHERE hh.KeyHD = ' + CAST(@p_KeyHD As VARCHAR) + ' '
				EXEC(@V_SQL)	
	
				INSERT INTO PIP_T_D_Billing_TransactionLog
				(KeyHD,LogDate,LogUser,[Description], LastStatusTransaction,Reason)
				SELECT  
				h.keyhd,@V_LastStatusTransDate AS LogDate,@p_UpdateUser AS LogUser,@V_Description_LST AS [Description],
				@V_LastStatusTransaction AS LastStatusTransaction,@p_AV_Remark AS Reason
				FROM #AV_PIP_T_H_SII_tmp h 

				IF @p_AV_IsApproved=0
				BEGIN
					IF @p_IncomeCode<>'TLC'
					BEGIN
					SET @V_SQL=
					'UPDATE a SET A.UpdateUser='''+@p_UpdateUser+''', a.UpdateDate='''+@V_LastStatusTransDate+''', a.[Status]=0, a.SendNo='''''+
					' FROM '+@m_TblCons+' a JOIN PIP_T_H_Billing h ON h.CompanyID = a.CompanyID AND h.LocationID = a.LocationID AND h.SendNo = a.SendNo'+
					' WHERE h.KeyHD='+CAST(@p_KeyHD AS VARCHAR)
					EXEC(@V_SQL)
					END
					UPDATE a SET a.isActive=0
					FROM PIP_T_H_Billing a JOIN PIP_T_H_Billing h ON h.CompanyID = a.CompanyID AND h.LocationID = a.LocationID AND h.SendNo = a.SendNo
					WHERE h.KeyHD=@p_KeyHD
				END
				IF @V_UserType_SeqNo = @V_WF_SeqNo_Active_Max AND @p_AV_IsApproved=1
				BEGIN
					DECLARE @v_Description1 VARCHAR(100), @v_keyHdbill INT, @V_tmp VARCHAR(MAX), @v_isupdateseqno BIT, @V_EntryUser VARCHAR(50)
					SET @v_isupdateseqno=CASE WHEN @p_IncomeCode='TLC' THEN 0 ELSE 1 END 
					CREATE TABLE #tmpBilling 
					(CompanyID VARCHAR(10), LocationID VARCHAR(3), TenantID VARCHAR(10), SuiteNo VARCHAR (50), BillNo VARCHAR(10), 
					ARBillNo VARCHAR(10), ARBillDate SMALLDATETIME, IncomeCode VARCHAR(10), 
					CurrencyID VARCHAR(10), TotalAmount MONEY, VAT MONEY, [Description1] VARCHAR(100), [Description2] VARCHAR(100), SendNo VARCHAR(10), KeyHDBill INT, BillDate SMALLDATETIME, EntryUser VARCHAR(50))
					DECLARE tamp_processbilling CURSOR FOR 
					SELECT bb.TenantID, aa.SuiteNo, bb.BillNo, aa.IncomeCode, bb.CurrencyID, bb.TotalAmount, bb.KeyHD, aa.Description1, aa.Description2, bb.sendno, aa.VAT, bb.billdate, bb.ARBillNo, bb.EntryUser
					FROM #AV_PIP_T_H_SII_tmp b  
					JOIN PIP_T_H_Billing bb ON b.CompanyID=bb.CompanyID AND b.LocationID=bb.LocationID AND b.SendNo=bb.SendNo
					JOIN PIP_T_D_Billing aa ON aa.KeyHD = bb.KeyHD 
					SET @V_keyHD = ISNULL((SELECT MAX(h.KeyHD) FROM AR_T_H_Billing h), 0)
					OPEN tamp_processbilling
					FETCH NEXT FROM tamp_processbilling INTO @V_TenantID, @v_suitenolist, @v_billno, @p_IncomeCode, @v_currencyid, @v_Amount, @v_keyHdbill, @v_Description1, @v_desc2, @p_sendNo, @V_Vat, @v_billdate,@V_ARBillNo,@V_EntryUser
					WHILE @@FETCH_STATUS=0
					BEGIN
						SET @m_Constanta='UTLBIR'+@p_CompanyID+@p_LocationID
						EXEC sp_GetGenerateAutoNumID @AutoNum = @m_Constanta, @IsUpdateSeqNo = @v_isupdateseqno, @p_IsShowRsl = 0, @p_rsl = @V_tmp OUT
						IF @v_isupdateseqno=1
							SET @V_ARBillNo=(SELECT val FROM dbo.SplitStringConvertToTable(@V_tmp,';') WHERE id=1)
						SET @v_ARBillDate=(SELECT CAST(val AS SMALLDATETIME) FROM dbo.SplitStringConvertToTable(@V_tmp,';') WHERE id=2)
						
						INSERT #tmpBilling
						VALUES (@p_CompanyID, @p_LocationID, @V_TenantID, @v_suitenolist, @v_billno, @V_ARBillNo, @v_ARbilldate,
						@p_IncomeCode,@v_currencyid,@v_Amount,@V_Vat,@v_Description1,@v_desc2,@p_sendNo,@v_keyHdbill,@v_billdate,@V_EntryUser)
						FETCH NEXT FROM tamp_processbilling INTO @V_TenantID, @v_suitenolist, @v_billno, @p_IncomeCode, @v_currencyid, @v_Amount, @v_keyHdbill, @v_Description1, @v_desc2, @p_sendNo, @V_Vat, @v_billdate,@V_ARBillNo,@V_EntryUser
					END
					CLOSE tamp_processbilling
					DEALLOCATE tamp_processbilling


					IF @p_IncomeCode<>'TLC'
					BEGIN
					
					--SELECT * FROM #tmpBilling
					
					SET @v_rsl=''
					SET @V_SQL='SELECT TOP 1 @p_rsl=CONVERT(VARCHAR(8),a.Period,112) FROM '+@m_TblCons+' a WHERE a.CompanyID='''+@p_CompanyID+''' and a.LocationID='''+@p_LocationID+''' and a.SendNo='''+@p_SendNo+''' '
					EXEC sp_executesql @V_SQL, N'@p_rsl VARCHAR(MAX) OUTPUT', @p_rsl = @v_rsl OUTPUT;
					DECLARE @v_Period SMALLDATETIME=''
					IF @v_rsl<>'' 
						SET @v_Period=CAST(@v_rsl AS SMALLDATETIME)
					INSERT UTL_S_Consumption (CompanyID, LocationID, Period, TenantID, IncomeCode, CurrencyID, 
					TotalAmount, Description1, Description2, Description3, SendDate, SendNo, BillingNo, 
					Status, UpdateUser, UpdateDate) 
					SELECT A.CompanyID, A.LocationID, @v_Period, A.TenantID, A.IncomeCode, A.CurrencyID,
					A.TotalAmount, A.Description1, A.Description2, '', @V_LastStatusTransDate, A.SendNo, A.ARBillNo, 0, @p_UpdateUser, @V_LastStatusTransDate
					FROM #tmpBilling A 
					Insert Into AR_T_H_Billing 
					(KeyHD, CompanyID, LocationID, BillNo, BillDate, TenantID, CurrencyID, SendNo, Cancel, Flag, StatusJob,UpdateUser, UpdateDate)
					SELECT ROW_NUMBER() OVER (ORDER BY a.ARBillNo)+@V_keyHD, a.companyid, a.locationid, a.arbillno, a.billdate, a.tenantid, a.currencyid, a.sendno, 'N', '','',a.EntryUser, @V_LastStatusTransDate
					FROM #tmpBilling a
					Insert Into AR_T_D_Billing (KeyHD, SeqNo, SuiteNo, IncomeCode, PeriodeFrom, PeriodeThru, Freq, Freqdesc, 
					Quantity, QuantityDesc, Price, Rate, Amount, VAT, Description1, Description2, Description3, InvoiceNo)
					SELECT ROW_NUMBER() OVER (ORDER BY a.ARBillNo)+@V_keyHD, 1, a.suiteno, a.incomecode, '', '',
					0, '', 0, '', 0, 0, a.totalAmount, a.Vat, a.Description1, a.Description2, '', ''
					FROM #tmpBilling a
					UPDATE A SET A.ARBillNo = B.ARBillNo FROM PIP_T_H_Billing A JOIN #tmpBilling B ON A.KeyHD=B.KeyHDBill
					SET @V_SQL=
					'UPDATE a SET a.ARBillNo=h.ARBillNo, A.UpdateUser='''+@p_UpdateUser+''', A.UpdateDate='''+@V_LastStatusTransDate+''''+
					' FROM '+@m_TblCons+' a JOIN #tmpBilling h ON h.CompanyID = a.CompanyID AND h.LocationID = a.LocationID AND h.BillNo = a.BillNo'
					EXEC(@V_SQL)
					
					END
					ELSE
					BEGIN
					UPDATE H SET H.SendNo=HH.SendNo	--, H.BillDate=A.ARBillDate 
					FROM AR_T_H_Billing H JOIN PIP_T_H_Billing HH ON HH.CompanyID = H.CompanyID AND HH.LocationID = H.LocationID AND HH.Flag = H.Flag AND HH.ARBillNo=H.BillNo
					JOIN #AV_PIP_T_H_SII_tmp HHH ON HHH.CompanyID = H.CompanyID AND HHH.LocationID = H.LocationID AND HHH.Flag = H.Flag AND HHH.SendNo=HH.SendNo 
					JOIN #tmpBilling A ON A.CompanyID=H.CompanyID AND A.LocationID=H.LocationID AND A.TenantID=H.TenantID AND A.ARBillNo=H.BillNo
					UPDATE A SET SendNo = bb.SendNo, UpdateUser = @p_UpdateUser, UpdateDate = @V_LastStatusTransDate, A.Cancel = 'Y'
					FROM AR_T_H_Billing A
					JOIN 
					(
						SELECT TOP 1 * FROM #tmpBilling bill
					) bb ON a.CompanyID=bb.CompanyID AND a.LocationID=bb.LocationID AND a.BillDate=bb.BillDate 
					WHERE a.Flag='t' 
					AND EXISTS (SELECT * FROM SysWebCommonValue AS swcv CROSS APPLY dbo.SplitStringConvertToTable(swcv.[Description],';') aa
								WHERE swcv.CommonGroup='SendUTLNotBilled' AND swcv.AppID='utl' AND swcv.IsDelete=0
								AND swcv.ID=a.CompanyID+a.LocationID+'tlc' AND aa.val=a.TenantID)  
					
					END

					DROP TABLE #tmpBilling
					SET @V_FinalApproved='Y'
				END
			
			END
		
			--Record Send Email
			BEGIN
				
				SELECT
				wf.TipeEmail, wf.SeqNo, wf.UserType, wf.MenuID, wf.ListEmployeeID,
				x.id AS SortIDEmployeeID,
				x.val AS EmployeeID,
				ISNULL(mhe.EmailAddress, '') AS To_EmailAddress,
				ISNULL(mhe.[Name],'') AS EmployeeName,
				(CASE 
					WHEN wf.TipeEmail = 'R' THEN 
						(
							SELECT gs.EnStr 
							FROM [dbo].[F_GetHashStringSQL] 
							(
								CONVERT(VARCHAR, GETDATE(), 112) + 
								REPLACE(REPLACE(CONVERT(VARCHAR, GETDATE(), 114), ':', ''), ':', '') + 
								x.val + 
								'1', 
								DEFAULT
							) gs
						) 
					ELSE 
						'' 
				END) AS ApprovedInfoID,
				(CASE 
					WHEN wf.TipeEmail = 'R' THEN 
						(
							SELECT gs.EnStr 
							FROM [dbo].[F_GetHashStringSQL] 
							(
								CONVERT(VARCHAR, GETDATE(), 112) + 
								REPLACE(REPLACE(CONVERT(VARCHAR, GETDATE(), 114), ':', ''), ':', '') + 
								x.val + 
								'0', 
								DEFAULT
							) gs
						) 
					ELSE 
						'' 
				END) AS DisapprovedInfoID, wf.companyid, wf.locationid, wf.billno, wf.billdate, wf.sendno
				INTO #F_SII_M_WorkFlow_tmp2
				FROM #F_SII_M_WorkFlow_tmp wf
				CROSS APPLY dbo.SplitStringConvertToTable(wf.ListEmployeeID, ';') x
				LEFT JOIN M_HRD_Employee mhe ON mhe.EmployeeID = x.val
				WHERE wf.TipeEmail <> '' AND wf.SeqNo>1

				--- final notif to AR
				INSERT #F_SII_M_WorkFlow_tmp2
				SELECT
				wf.TipeEmail, wf.SeqNo, wf.UserType, wf.MenuID, wf.ListEmployeeID,
				1 AS SortIDEmployeeID,
				wf.ListEmployeeID AS EmployeeID,
				ISNULL(
				STUFF( 
				(
					SELECT 
					';'+a.emailaddress 
					FROM
					(
						SELECT DISTINCT mhe.EmailAddress 
						FROM #F_SII_M_WorkFlow_tmp a 
						CROSS APPLY dbo.SplitStringConvertToTable(a.ListEmployeeID,';') aa
						JOIN M_HRD_Employee AS mhe ON mhe.EmployeeID=aa.val
						WHERE a.SeqNo=wf.SeqNo 
					) a 
					FOR XML PATH ('')
				),1,1,''),'') AS To_EmailAddress,
				'AR Team' AS EmployeeName,
				'' AS ApprovedInfoID, '' AS DisapprovedInfoID, wf.companyid, wf.locationid, wf.billno, wf.billdate, wf.sendno
				FROM #F_SII_M_WorkFlow_tmp wf
				WHERE wf.SeqNo=1 

				--begin menentukan 1 employee dr Usertype yg mempunyai > 1 employee
				IF EXISTS
				(
					SELECT wf.* 
					FROM #F_SII_M_WorkFlow_tmp2 wf
					WHERE wf.TipeEmail = 'N'
					AND wf.SortIDEmployeeID > 1
				)
				BEGIN
					DECLARE @V_Tbl_tmp1 TABLE ( Value VARCHAR(8000) )
					DECLARE @V_Tbl_tmp2 TABLE ( UserType VARCHAR(50), EmployeeID VARCHAR(50) ) 
		
					SET @V_SQL = '' 
					SET @V_SQL = @V_SQL + 'SELECT '
					SET @V_SQL = @V_SQL + ISNULL(
										  STUFF(
										  ( 
												SELECT DISTINCT
												(CASE WHEN wf.UserType = 'USER' THEN 
													'+ ''' + wf.UserType + ''' + '','''+' + ISNULL((SELECT TOP 1 swu.employeeid FROM SysWebUser AS swu WHERE swu.UserID=h.SendUser AND swu.IsActive=1),h.SendUser)'+ '+' + ''';'' '
													ELSE
													'+ ''' + wf.UserType + ''' + '','''+' + ISNULL((SELECT TOP 1 swu.employeeid FROM SysWebUser AS swu WHERE swu.UserID=h.'+wf.UserType+'ApprovedUser AND swu.IsActive=1),h.'+wf.UserType+'ApprovedUser) '+ '+' +  ''';'' '
												END)
												FROM #F_SII_M_WorkFlow_tmp2 wf
												WHERE wf.TipeEmail = 'N'
												AND wf.SortIDEmployeeID > 1 AND wf.SeqNo>1
												FOR XML PATH('')
										  )
										  , 1, 1, '')
										  , '')
					SET @V_SQL = @V_SQL + 'FROM #AV_PIP_T_H_SII_tmp h '

					INSERT INTO @V_Tbl_tmp1
					EXEC (@V_SQL)

					INSERT INTO @V_Tbl_tmp2
					SELECT
					ISNULL((SELECT v.val FROM dbo.SplitStringConvertToTable(x.val, ',') v WHERE v.id = 1), '') AS UserType,
					ISNULL((SELECT v.val FROM dbo.SplitStringConvertToTable(x.val, ',') v WHERE v.id = 2), '') AS EmployeeID  
					FROM @V_Tbl_tmp1 ls
					CROSS APPLY dbo.SplitStringConvertToTable(ls.Value, ';') x
					WHERE x.val <> ''
		
					DELETE x
					FROM @V_Tbl_tmp2 x
					WHERE NOT EXISTS 
					(
						SELECT wf.* 
						FROM #F_SII_M_WorkFlow_tmp2 wf
						WHERE wf.UserType = x.UserType 
						AND wf.EmployeeID = x.EmployeeID
					) 
			
					DELETE wf 
					FROM #F_SII_M_WorkFlow_tmp2 wf
					INNER JOIN @V_Tbl_tmp2 x ON x.UserType = wf.UserType 
					WHERE x.EmployeeID <> wf.EmployeeID
				END 
				--End menentukan 1 employee dr Usertype yg mempunyai > 1 employee						

	
				CREATE TABLE #SysWebInfo_tmp1
				(
					UserType VARCHAR(50), MenuID VARCHAR(20), EmployeeID VARCHAR(50), IsApproved VARCHAR(30), InfoID VARCHAR(200),
					Description1 VARCHAR(8000), 
					Description2 VARCHAR(8000), 
					Description3 VARCHAR(8000)
				)
				IF @p_AV_IsApproved = 1
				BEGIN	
					IF @p_AV_IsUpdate = 1
					BEGIN
						INSERT INTO #SysWebInfo_tmp1
						SELECT x.*,
						(
							'UserType=' + x.UserType +
							@V_Str2 +
							'MenuID=' + x.MenuID +
							@V_Str2 +
							'Mn_EmployeeID=' + x.EmployeeID +
							@V_Str2 +
							'IsApproved=' + x.IsApproved +
							@V_Str2 +
							'Url_FolerView=' + @p_AV_UrlWebFolder +  
							@V_Str2 +
							'Path_FolderAttachments=' + @p_AV_Path_FolderAttachments +
							@V_Str2 +
							'KeyHD=' + CAST(@p_KeyHD AS VARCHAR) +
							@V_Str2 +
							'LastDate='+@V_LastStatusTransDate +
							@V_Str2 +
							'IncomeCode='+@p_IncomeCode +
							@V_Str2 +
							'SendNo='+@p_SendNo
						) AS Description1,
						'KeyHD=' + CAST(@p_KeyHD AS VARCHAR) 
						AS Description2, 
						'LastStatusTransDate=' + @V_LastStatusTransDate AS Description3
						FROM
						( 
							SELECT 
							x.UserType, x.MenuID, x.EmployeeID, 'true' AS IsApproved, x.ApprovedInfoID AS InfoID 
							FROM #F_SII_M_WorkFlow_tmp2 x 
							WHERE x.TipeEmail = 'R'
							UNION ALL
							SELECT 
							x.UserType, x.MenuID, x.EmployeeID, 'false' AS IsApproved, x.DisapprovedInfoID AS InfoID 
							FROM #F_SII_M_WorkFlow_tmp2 x 
							WHERE x.TipeEmail = 'R'
						) x 	
			
					END
				END
	
	
				DECLARE @V_From_Name VARCHAR(500)
				DECLARE @V_From_EmailAddress VARCHAR(500)
				DECLARE @V_CC_EmailAddress VARCHAR(MAX)
				DECLARE @V_BCC_EmailAddress VARCHAR(MAX)
				DECLARE @V_Tbl_Tmp TABLE ( TipeEmail VARCHAR(10), BodyEmail VARCHAR(MAX) )
	
				SELECT TOP 1
				@V_From_Name = mhe.[Name],
				@V_From_EmailAddress = s.val 
				FROM M_HRD_Employee mhe
				CROSS APPLY dbo.SplitStringConvertToTable(mhe.EmailAddress, ';') s
				WHERE mhe.EmployeeID = @p_UpdateUser
				AND s.val <> ''
				ORDER BY s.id
	
				SET @V_BCC_EmailAddress =
				ISNULL((
				SELECT s.Description 
				FROM syswebcommonvalue s 
				WHERE s.CommonGroup = 'BCC' 
				and s.APPID = 'PIP' AND s.IsDelete=0),'')
	
				SET @V_From_Name = ISNULL(@V_From_Name, '')
				SET @V_From_EmailAddress = ISNULL(@V_From_EmailAddress, '')
				SET @V_CC_EmailAddress = ISNULL(@V_CC_EmailAddress, '')
				SET @V_BCC_EmailAddress = ISNULL(@V_BCC_EmailAddress, '')


				--body Email
				BEGIN 
		
					INSERT INTO @V_Tbl_Tmp
					SELECT 
					'ALL',
					'<table width="100%" cellpadding="0" cellspacing="0"> ' +
					'<tr> ' +
					'	<td> ' +
					'		Dear [EmployeeName], ' +
					'	</td> ' +
					'</tr> ' +
					'<tr style="height:20px;"> <td></td></tr> ' +
					'[HeadingRequest]' +
					'<tr> ' +
					'	<td> ' +
					'		<table width="100%" cellpadding="0" cellspacing="0"> ' +
					ISNULL(
					(
						SELECT
						'		<tr> ' +
						'			<td width="20%"> Name </td> ' +
						'			<td width="1%"> : </td> ' +
						'			<td> '+mhe.[Name] + ' </td> ' +
						'		</tr> ' +
						'		<tr> ' +
						'			<td> Position </td> ' +
						'			<td> : </td> ' +
						'			<td> '+mhjt.[Description] +' </td> ' +
						'		</tr> ' +
						'		<tr> ' +
						'			<td> Department </td> ' +
						'			<td> : </td> ' +
						'			<td> '+mpc.[Description] + ' </td> ' +
						'		</tr> ' +
						'		<tr> ' +
						'			<td> Company </td> ' +
						'			<td> : </td> ' +
						'			<td> '+swc.CompanyName + ' </td> ' +
						'		</tr> ' +
						'		<tr> ' +
						'			<td> Send No </td> ' +
						'			<td> : </td> ' +
						'			<td> ' + h.SendNo + ' </td> ' +
						'		</tr> ' +
						'		<tr> ' +
						'			<td> Send Date </td> ' +
						'			<td> : </td> ' +
						'			<td> ' + convert(varchar, h.SendDate, 106) + ' </td> ' +
						'		</tr> '+
						'<tr style="height:20px;"> <td></td></tr> ' +
						'		<tr> ' +
						'			<td> Income </td> ' +
						'			<td> : </td> ' +
						'			<td> ' + @p_IncomeCode + ' (' + (SELECT tmhi.[Description] FROM THD_M_H_Income AS tmhi WHERE tmhi.IncomeCode=@p_IncomeCode) + ') </td> ' +
						'		</tr> ' +
						'		<tr> ' +
						'			<td> Total Amount </td> ' +
						'			<td> : </td> ' +
						'			<td> ' + CONVERT(VARCHAR,
													(SELECT SUM(hh.TotalAmount) 
													 FROM PIP_T_H_Billing h JOIN PIP_T_H_Billing hh 
													 ON hh.CompanyID = h.CompanyID AND hh.LocationID = h.LocationID AND hh.SendNo = h.SendNo 
						 							 WHERE h.KeyHD=@p_KeyHD),1) + ' </td> ' +
						'		</tr> '
						FROM #AV_PIP_T_H_SII_tmp h JOIN M_HRD_Employee AS mhe ON h.entryuser=mhe.EmployeeID 
						JOIN M_HRD_JobTitle AS mhjt ON mhjt.JobTitleID = mhe.JobTitleID
						JOIN M_ProfitCenter AS mpc ON mhe.ProfitCenterNo=mpc.ProfitCenterNo
						JOIN SysWebCompany AS swc ON h.companyid=swc.CompanyID
					) 
					, '') +
					'		</Table> ' +
					'	</td> ' +
					'</tr> ' 
		
					IF @p_AV_IsApproved = 1
					BEGIN
						INSERT INTO @V_Tbl_Tmp
						SELECT
						'R',
						'<tr style="height:20px;"> <td></td></tr> ' +
						'<tr><td>Please see the attachment for <b>'+CASE WHEN @p_IncomeCode='TLC' THEN 'Billing Summary Telephone' ELSE 'Monthly Consumption Report' END+'</b></td></tr> ' +
						'<tr style="height:20px;"> <td></td></tr> ' +
						'<tr> ' +
						'	<td> ' +
						'		<a href="' + @p_AV_UrlBase + '/Secure/P_SendUTL.aspx?InfoID=[ApprovedInfoID]' + '"> Approved </a> '+ 
						'		&nbsp; / &nbsp; ' +
						'		<a href="' + @p_AV_UrlBase + '/Secure/P_SendUTL.aspx?InfoID=[DisapprovedInfoID]' + '"> Disapproved </a> ' +
						'	</td> ' +
						'</tr> '	
					END		 
		
					INSERT INTO @V_Tbl_Tmp
					SELECT
					'N',
					'<tr style="height:20px;"> <td></td></tr> ' +
					'<tr> ' +
					'	<td colspan="3"> ' +
					'		' + @V_Description_LST +
					'	</td> ' +
					'</tr> '
					IF @p_AV_IsApproved = 1 AND @V_UserType_SeqNo = @V_WF_SeqNo_Active_Max
					BEGIN
					INSERT INTO @V_Tbl_Tmp
					SELECT
					'N',
					'<tr style="height:20px;"> <td></td></tr> ' +
					'<tr> ' +
					'	<td colspan="3"> ' +
					'		' + 'AR Billing No. ' + (SELECT TOP 1 pthb.ARBillNo FROM PIP_T_H_Billing AS pthb 
			 										WHERE pthb.CompanyID=@p_CompanyID AND pthb.LocationID=@p_LocationID 
			 										AND pthb.SendNo=@p_SendNo ORDER BY pthb.ARBillNo)
			 									  + ' - '
												 + (SELECT TOP 1 pthb.ARBillNo FROM PIP_T_H_Billing AS pthb 
			 										WHERE pthb.CompanyID=@p_CompanyID AND pthb.LocationID=@p_LocationID 
			 										AND pthb.SendNo=@p_SendNo ORDER BY pthb.ARBillNo DESC) +			 		                  
					'	</td> ' +
					'</tr> '
					END 

		
					IF @p_AV_IsApproved = 0
					BEGIN
						/*
						IF EXISTS 
						(
							SELECT * 
							FROM ##AV_AP_T_H_Notes_tmp h 
							WHERE 
							(
								(h.CompanyID = 'I00024012' AND h.ReFNo = '2023040004')
								OR 
								(h.CompanyID = 'I00002012' AND h.ReFNo IN ('2023040004', '2023040003', '2023040005'))
							)
						)
						BEGIN
							SET @p_Remark = 'inputan (Double)'
						END
						*/
				
						INSERT INTO @V_Tbl_Tmp
						SELECT
						'N',
						'<tr style="height:20px;"> <td></td></tr> ' +
						'<tr> ' +
						'	<td colspan="3"> ' +
						'		<table width="100%" cellpadding="0" cellspacing="0"> ' +
						'		<tr> ' +
						'			<td width="20%" valign="top"> Reason for disapproval </td> ' +
						'			<td width="1%" valign="top"> : </td> ' +
						'			<td valign="top"> ' + @p_AV_Remark + ' </td> ' +
						'		</tr> ' +
						'		</Table> ' +
						'	</td> ' +
						'</tr> '	
					END
		
					INSERT INTO @V_Tbl_Tmp
					SELECT
					'ALL',
					'</Table> '
		
				END

				SELECT 
				x.TipeEmail,
				x.SeqNo,
				x.UserType,
				x.MenuID, 
				x.ListEmployeeID,
				x.SortIDEmployeeID,
				x.EmployeeID,
				(
					'UTL SEND UTILITIES ' + @p_IncomeCode + ' PERIOD : ' + STUFF(convert(varchar, @v_billdate, 106),1,3,'') + ' ' +
					(CASE WHEN x.TipeEmail = 'R' THEN '(REQUEST) ' ELSE '(NOTIFICATION) ' END) + ' Send# ' + x.SendNo
				) AS SubjectEmail,
				@V_From_EmailAddress AS From_EmailAddress,
				@V_From_Name AS From_Name,
				x.To_EmailAddress,
				(CASE WHEN x.UserType = 'USER' AND @p_AV_IsApproved = 1 AND @V_UserType_SeqNo = @V_WF_SeqNo_Active_Max THEN @V_CC_EmailAddress ELSE '' END) AS CC_EmailAddress,
				@V_BCC_EmailAddress AS BCC_EmailAddress,
		 
				(
					REPLACE(REPLACE(REPLACE(REPLACE(
					(
						SELECT
						(CASE 
							WHEN x.TipeEmail = 'R' THEN
								REPLACE
								( 
								REPLACE
								(
									REPLACE
									(
										e.BodyEmail,
										'[ApprovedInfoID]', '[Page]_'+x.CompanyID+'_'+x.LocationID+'_'+x.sendno+'_'+REPLACE(x.EmployeeID,'_','')+'_'+x.ApprovedInfoID
									), 
									'[DisapprovedInfoID]', '[Page]_'+x.CompanyID+'_'+x.LocationID+'_'+x.sendno+'_'+REPLACE(x.EmployeeID,'_','')+'_'+x.DisapprovedInfoID
								), '[HeadingRequest]', 
								'<tr> ' +
								'	<td> ' +
								'		This request below need your approval, ' +
								'	</td> ' +
								'</tr> ' +
								'<tr style="height:20px;"> <td></td></tr> '
								 )
							ELSE 
								REPLACE(e.BodyEmail,'[HeadingRequest]','') 
						 END) + ' ' 
						FROM @V_Tbl_Tmp e 
						WHERE e.TipeEmail IN (x.TipeEmail, 'ALL')  
						FOR XML PATH('')
					)
					, '&lt;', '<'), '&gt;', '>'), '&amp;', '&'),'[EmployeeName]',CASE WHEN x.seqno=1 THEN '' ELSE 'Mr/Ms. ' END+x.EmployeeName)
				) AS BodyEmail,
				x.ApprovedInfoID,
				x.DisapprovedInfoID,
				ISNULL((SELECT ii.[Description1] FROM #SysWebInfo_tmp1 ii WHERE ii.InfoID=x.ApprovedInfoID),'') ApproveInfoToken,
				ISNULL((SELECT ii.[Description1] FROM #SysWebInfo_tmp1 ii WHERE ii.InfoID=x.DisapprovedInfoID),'') DisapproveInfoToken,
				@p_KeyHD KeyHD, CASE WHEN @V_FinalApproved='Y' THEN @V_LastStatusTransDate ELSE CAST('' AS SMALLDATETIME) END ARBillDate, 
				x.companyid, x.locationid, x.sendno, x.billdate, @V_FinalApproved FinalApproved, @p_IncomeCode IncomeCode, @V_ARBillNo ARBillNo, @v_billno billno, '' ErrMsg
				FROM #F_SII_M_WorkFlow_tmp2 x
				ORDER BY x.TipeEmail DESC, x.SortIDEmployeeID, x.SeqNo
	
				DROP TABLE #F_SII_M_WorkFlow_tmp2
				DROP TABLE #SysWebInfo_tmp1
			END
		
		END
	
		DROP TABLE #AV_PIP_T_H_SII_tmp
		DROP TABLE #F_SII_M_WorkFlow_tmp
		
	END
	--ELSE
	--BEGIN
	--	SELECT '' ErrMsg, @p_IncomeCode IncomeCode, @p_sendNo sendNo, @V_LastStatusTransDate ARBillDate, CAST('' AS SMALLDATETIME) billdate, 'Y' FinalApproved, '' billno, '' arbillno
	--END
	SET @end_time = GETDATE();
	--PRINT DATEDIFF(ms, @start_time, @end_time)/1000.0
	
END

IF LEFT(@p_Tipe,1) = '2'	
BEGIN
	EXEC spUTL_T_Utilities_Update @p_Tipe='3', @p_AV_UserType='USER', @p_S_ParamField=@p_S_ParamField, @p_S_ParamOrder=@p_S_ParamOrder,@p_IncomeCode=@p_IncomeCode,
							@p_CompanyID=@p_CompanyID, @p_LocationID=@p_LocationID, @p_SendNo=@p_SendNo, @p_rsl=@v_rsl OUT
	
	CREATE TABLE #tmpConsumption_1 (Nomor INT, MeterNo VARCHAR(50), TenantID VARCHAR(10), TenantName VARCHAR(500), RateGroup VARCHAR(50), TotalAmount MONEY, 
									BillNo VARCHAR(10), ARBillNo VARCHAR(10), SendDate SMALLDATETIME, SendNo VARCHAR(10), CurrencyID VARCHAR(3), SuiteNo VARCHAR(50))
	--PRINT @v_rsl
	INSERT #tmpConsumption_1
	EXEC(@v_rsl)

 	SET @v_billdate=ISNULL((SELECT TOP 1 athb.BillDate FROM AR_T_H_Billing AS athb WHERE athb.CompanyID=@p_CompanyID AND athb.LocationID=@p_LocationID AND athb.SendNo=@p_SendNo),CAST('' AS SMALLDATETIME))
	DECLARE @V_FolderPDF VARCHAR(8000)=@p_S_FolderPDF+'THD\BIR\'+@p_CompanyID+'_'+@p_LocationID+'\'+CAST(YEAR(@v_billdate) AS VARCHAR)+'-'+RIGHT('0'+CAST(MONTH(@v_billdate) AS VARCHAR),2)
	CREATE TABLE #tmpFiles (subdirectory VARCHAR(8000), depth INT, [file] INT)
	INSERT #tmpfiles EXEC master.sys.xp_dirtree @V_FolderPDF, 1, 1 
	
	--SELECT * FROM #tmpfiles
	
	SELECT TOP 1 a.*
	, 
CAST(
'<tr>'+
'<td>'+
'<div class="row mt-1 mb-1 py-2 border rounded shadow-sm CUS-fz-5" style="margin:auto;">'+
'<div class="col">'+
'<script>'+
'function doAction(a, b) {
   $("#ContentPlaceHolder1_TextBox6").val(a + '';'' + b);
      setTimeout("__doPostBack(''ctl00$ContentPlaceHolder1$TextBox6'','''')", 0);
   }'+
'</script>'+
'<table cellspacing="0" cellpadding="0" class="table-sm table-borderless mb-0 w-100" id="tbl_Detail" style="border-color:#394376;border-width:0px;border-collapse:collapse;">
<tbody>
    <tr class="CUS-fz-5 dtgrdhd-custom1 CUS-bg-Color-1">'+
'       <td align="left" style="width:2%;">No</td>'+
'       <td align="left" style="width:10%;">'+CASE WHEN @p_IncomeCode<>'TLC' THEN 'Meter No' ELSE 'Phone No' END+'</td>'+
'       <td align="left" style="width:35%;">Tenant</td>'+
'       <td align="left" style="width:10%;">Suite No</td>'+
CASE WHEN @p_IncomeCode<>'TLC' THEN 
'       <td align="left" style="width:10%;">Rate Group</td>'
ELSE '' END+
'       <td align="left" style="width:10%;">Bill No</td>'+
'       <td align="left" style="width:10%;">AR Bill No</td>'+
'       <td align="right" style="width:15%;">Total Amount</td>'+
'    </tr>'+
ISNULL(
REPLACE(REPLACE(
REPLACE(
(
	SELECT
'   <tr class="CUS-fz-5 dtgrddtalt-custom1">'+	  
'   <td align="left" style="width:2%;">'+CAST(ROW_NUMBER() OVER (ORDER BY (SELECT NULL)) AS VARCHAR)+'</td>'+
'   <td align="left" style="width:10%;">'+ab.MeterNo+'</td>'+
'   <td align="left" style="width:35%;">'+ab.TenantID+' '+ab.TenantName+'</td>'+
'   <td align="left" style="width:10%;">'+ab.SuiteNo+'</td>'+
CASE WHEN @p_IncomeCode<>'TLC' THEN
'   <td align="left" style="width:10%;">'+ab.RateGroup+'</td>'
ELSE
''
END+
'   <td align="left" style="width:10%;">'+ab.BillNo+'</td>'+
'   <td align="left" style="width:10%;">'+
CASE WHEN @v_billdate=''  
	 OR NOT EXISTS (SELECT * FROM #tmpFiles tf 
	              WHERE tf.[file]=1 AND tf.subdirectory=a.CompanyID + '_' + A.LocationID + '_' + A.ARBillNo + '.pdf') THEN
	--ab.ARBillNo
	'<a href="" onclick="doAction('''+REPLACE(@V_FolderPDF,'\','\\')+''','''+(@p_CompanyID+'_'+@p_LocationID+'_'+ab.ARBillNo)+''');return false;" class="CUS-lbtn-1">'+ab.ARBillNo+'</a>'
ELSE
	-- I00020022_L01_2025040002
	'<a href="" onclick="doAction('''+REPLACE(@V_FolderPDF,'\','\\')+''','''+(@p_CompanyID+'_'+@p_LocationID+'_'+ab.ARBillNo)+''');return false;" class="CUS-lbtn-1">'+ab.ARBillNo+'</a>' 
END+
'</td>'+
'   <td align="right" style="width:15%;">'+REPLACE(CONVERT(VARCHAR,ab.TotalAmount,1),'.00','')+'</td>'+
'   </tr>'
	FROM #tmpConsumption_1 ab  
	FOR XML PATH ('')
)
,'&lt;','<')
,'&gt;','>'),'&#x0D;','')
,'<td colspan="13"><span style="font-weight:normal;color:grey;">No Record Found .....</span></td>')  + 
'</tbody>
</table>'+
'</div>'+
'</div>'+
'</td>'+
'</tr>' AS VARCHAR(MAX)) InfoDetail 
,
'<div class="input-group-append rounded">
<a id="lblInfo" 
    href="" 
    class="btn btn-sm CUS-btn-outline-PColor-1 fz-custom2 btn-custom1 focus-ring text-decoration-none text-secondary border rounded px-2"
    style="color:black;margin-left:1px;margin-bottom:0px;--bs-focus-ring-width:0px;" onclick="return false;">
    <svg xmlns="http://www.w3.org/2000/svg" style="margin-bottom:1px;" width="15" height="15" fill="currentColor" class="bi bi-info-circle-fill" viewBox="0 0 16 16">
        <path d="M8 16A8 8 0 1 0 8 0a8 8 0 0 0 0 16zm.93-9.412-1 4.705c-.07.34.029.533.304.533.194 0 .487-.07.686-.246l-.088.416c-.287.346-.92.598-1.465.598-.703 0-1.002-.422-.808-1.319l.738-3.468c.064-.293.006-.399-.287-.47l-.451-.081.082-.381 2.29-.287zM8 5.5a1 1 0 1 1 0-2 1 1 0 0 1 0 2z"/>
    </svg>
<div id="lblInfo_PopOverContent" style="display:none;">
    <div class="CUS-fz-4">
        <div class="row">
            <div class="col font-weight-bold">
                Utilties Sent By :
            </div>
        </div>
        <div class="row mt-1">
            <div class="col">
				'+ISNULL((SELECT swu.UserName
				          FROM M_HRD_Employee mhe LEFT JOIN syswebuser swu ON mhe.EmployeeID=swu.employeeid   
				          WHERE mhe.employeeid=a.SendUser),a.SendUser)+
            '</div>
        </div>
        <div class="row mt-1">
            <div class="col">
                '+convert(varchar, a.SendDate, 106) + ' ' + LEFT(CONVERT(varchar,a.SendDate,108),5)+
            '</div>
        </div>'+
        CASE WHEN a.isDHApproved=0 AND a.DHApprovedUser<>'' AND a.isSendUser=0 THEN 
        '<div class="row my-2" >
            <div class="col">
                <div class="border border-top-0 border-left-0 border-right-0 "></div>
            </div>
        </div> 
		<div class="row mt-1">
            <div class="col font-weight-bold">
                DH Void By :
            </div>
        </div>        
        <div class="row mt-1">
            <div class="col">
				'+ISNULL((SELECT swu.UserName
				          FROM M_HRD_Employee mhe LEFT JOIN syswebuser swu ON mhe.EmployeeID=swu.employeeid   
				          WHERE mhe.employeeid=a.DHApprovedUser),a.DHApprovedUser)+
            '</div>
        </div>
        <div class="row mt-1">
            <div class="col">
                '+convert(varchar, a.DHApprovedDate, 106) + ' ' + LEFT(CONVERT(varchar,a.DHApprovedDate,108),5)+
            '</div>
        </div>
		<div class="row mt-1">
            <div class="col font-weight-bold">
                Void Reason :
            </div>
        </div>        
        <div class="row mt-1">
            <div class="col">
                '+a.DHApprovedReason+
            '</div>
        </div>'         
		WHEN a.isDHApproved=1 THEN 
        '<div class="row my-2" >
            <div class="col">
                <div class="border border-top-0 border-left-0 border-right-0 "></div>
            </div>
        </div> 
		<div class="row mt-1">
            <div class="col font-weight-bold">
                DH Approved By :
            </div>
        </div>        
        <div class="row mt-1">
            <div class="col">
				'+ISNULL((SELECT swu.UserName
				          FROM M_HRD_Employee mhe LEFT JOIN syswebuser swu ON mhe.EmployeeID=swu.employeeid   
				          WHERE mhe.employeeid=a.DHApprovedUser),a.DHApprovedUser)+
            '</div>
        </div>
        <div class="row mt-1">
            <div class="col">
                '+convert(varchar, a.DHApprovedDate, 106) + ' ' + LEFT(CONVERT(varchar,a.DHApprovedDate,108),5)+
            '</div>
        </div>'        
        ELSE '' END +
		CASE WHEN a.isGMApproved=0 AND a.GMApprovedUser<>'' THEN 
        '<div class="row my-2" >
            <div class="col">
                <div class="border border-top-0 border-left-0 border-right-0 "></div>
            </div>
        </div> 
		<div class="row mt-1">
            <div class="col font-weight-bold">
                GM Void By :
            </div>
        </div>        
        <div class="row mt-1">
            <div class="col">
				'+ISNULL((SELECT swu.UserName
				          FROM M_HRD_Employee mhe LEFT JOIN syswebuser swu ON mhe.EmployeeID=swu.employeeid   
				          WHERE mhe.employeeid=a.GMApprovedUser),a.GMApprovedUser)+
            '</div>
        </div>
        <div class="row mt-1">
            <div class="col">
                '+convert(varchar, a.GMApprovedDate, 106) + ' ' + LEFT(CONVERT(varchar,a.GMApprovedDate,108),5)+
            '</div>
        </div>
        <div class="row mt-1">
            <div class="col">
                '+a.GMApprovedReason+
            '</div>
        </div>'         
        WHEN a.isGMApproved=1 THEN 
        '<div class="row my-2" >
            <div class="col">
                <div class="border border-top-0 border-left-0 border-right-0 "></div>
            </div>
        </div> 
		<div class="row mt-1">
            <div class="col font-weight-bold">
                GM Approved By :
            </div>
        </div>        
        <div class="row mt-1">
            <div class="col">
				'+ISNULL((SELECT swu.UserName
				          FROM M_HRD_Employee mhe LEFT JOIN syswebuser swu ON mhe.EmployeeID=swu.employeeid   
				          WHERE mhe.employeeid=a.GMApprovedUser),a.GMApprovedUser)+
            '</div>
        </div>
        <div class="row mt-1">
            <div class="col">
                '+convert(varchar, a.GMApprovedDate, 106) + ' ' + LEFT(CONVERT(varchar,a.GMApprovedDate,108),5)+
            '</div>
        </div>'        
        ELSE '' END +
    '</div>
</div>
<script>
F_BS_5_popover(''lblInfo'', ''lblInfo_PopOverContent'', ''<span class="CUS-fz-5 fw-bold">INFO </span>'', "CUS-popover-tmp", "focus");
</script>
</a>
</div>' InfoUTL, count_det=ISNULL((SELECT COUNT(*) FROM #tmpConsumption_1 ab),0)
, ARBillDate=@v_billdate
	FROM PIP_T_H_Billing a JOIN SysWebLocation AS swl ON swl.CompanyID=a.CompanyID AND swl.LocationID=a.LocationID 
	JOIN syswebuser swu ON swu.employeeid=a.EntryUser 
	WHERE a.SendNo=@p_SendNo AND a.CompanyID=@p_CompanyID AND a.LocationID=@p_LocationID
		
	DROP TABLE #tmpConsumption_1
	DROP TABLE #tmpfiles
	
END 
IF @p_Tipe = '6'
BEGIN
	SELECT '' AS [Sort_Value], 'None' AS [Sort_Text]
	UNION ALL
	SELECT 'a.TenantID ' AS [Sort_Value], 'Tenant ID' AS [Sort_Text]
	UNION ALL
	SELECT 'a.RateGroup ' AS [Sort_Value], 'Rate Group' AS [Sort_Text]
	UNION ALL
	SELECT 'a.MeterNo ' AS [Sort_Value], CASE WHEN @p_IncomeCode='TLC' THEN 'Phone No' ELSE 'Meter No' END AS [Sort_Text]
	UNION ALL
	SELECT 'a.BillNo ' AS [Sort_Value], 'Bill No' AS [Sort_Text]
	UNION ALL
	SELECT 'a.ARBillNo ' AS [Sort_Value], 'AR Bill No' AS [Sort_Text]
END
IF @p_Tipe='3'
BEGIN
	/*
	StatusApproval	1 : Outstanding
					2 : Approved
					3 : Void
	*/
	-- ;;;;;;
	-- ;;;;;;20250331
	DECLARE @V_Condition VARCHAR(8000) = '', @V_PeriodAppr VARCHAR(8)
	IF @p_AV_UserType='USER'
	BEGIN
		DECLARE @V_TenantIDCond VARCHAR(1), @V_MeterNoCond VARCHAR(1)
		DECLARE @V_BillNoStart VARCHAR(10), @V_BillNoEnd VARCHAR(10)
		CREATE TABLE #v_tbltenantlist (TenantID VARCHAR(10))
		CREATE TABLE #v_tblmeternolist (MeterNo VARCHAR(50))

		DECLARE @V_StrTenantList VARCHAR(MAX)=
		(
			SELECT REPLACE(REPLACE((REPLACE(aa.val,'][',';')),'[',''),']','') TenantIDList 
			FROM dbo.SplitStringConvertToTable(@p_S_ParamField,';') a CROSS APPLY dbo.SplitStringConvertToTable(a.val,'|') aa 
			WHERE a.id=1 AND aa.id=1
		)
		INSERT #v_tbltenantlist
		SELECT aa.val    
		FROM dbo.SplitStringConvertToTable(@V_StrTenantList,';') aa 
		WHERE aa.val<>''
		SET @V_TenantIDCond=ISNULL((SELECT aa.val FROM dbo.SplitStringConvertToTable(@p_S_ParamField,';') a 
							CROSS APPLY dbo.SplitStringConvertToTable(a.val,'|') aa
							WHERE a.id=1 AND aa.id=2),'')

		DECLARE @V_StrMeterList VARCHAR(MAX)=
		(
			SELECT REPLACE(REPLACE((REPLACE(aa.val,'][',';')),'[',''),']','') MeterNoList 
			FROM dbo.SplitStringConvertToTable(@p_S_ParamField,';') a CROSS APPLY dbo.SplitStringConvertToTable(a.val,'|') aa 
			WHERE a.id=2 AND aa.id=1
		)
		INSERT #v_tblmeternolist
		SELECT aa.val    
		FROM dbo.SplitStringConvertToTable(@V_StrMeterList,';') aa 
		WHERE aa.val<>''
		SET @V_MeterNoCond=ISNULL((SELECT aa.val FROM dbo.SplitStringConvertToTable(@p_S_ParamField,';') a 
							CROSS APPLY dbo.SplitStringConvertToTable(a.val,'|') aa
							WHERE a.id=2 AND aa.id=2),'')
		SET @V_BillNoStart=(SELECT a.val FROM dbo.SplitStringConvertToTable(@p_S_ParamField,';') a WHERE a.id=3)
		SET @V_BillNoEnd=(SELECT a.val FROM dbo.SplitStringConvertToTable(@p_S_ParamField,';') a WHERE a.id=4)

		DECLARE @V_Sort VARCHAR(8000) = ''
		IF @V_BillNoStart<>'' AND @V_BillNoEnd<>''
			SET @V_Condition = @V_Condition + CASE WHEN @V_Condition<>'' THEN 'AND ' ELSE '' END + 'a.BillNo BETWEEN ''' + @V_BillNoStart + ''' AND ''' + @V_BillNoEnd + ''''
		IF EXISTS (SELECT * FROM #v_tbltenantlist)
			SET @V_Condition = @V_Condition + CASE WHEN @V_Condition<>'' THEN 'AND ' ELSE '' END + CASE WHEN @V_TenantIDCond='0' THEN 'NOT ' ELSE '' END + 'a.TenantID IN (SELECT zz.val FROM dbo.SplitStringConvertToTable('''+@V_StrTenantList+''','';'') zz WHERE zz.val=a.TenantID) '
		IF EXISTS (SELECT * FROM #v_tblmeternolist)
			SET @V_Condition = @V_Condition + CASE WHEN @V_Condition<>'' THEN 'AND ' ELSE '' END + CASE WHEN @V_MeterNoCond='0' THEN 'NOT ' ELSE '' END + 'a.MeterNo IN (SELECT zz.val FROM dbo.SplitStringConvertToTable('''+@V_StrMeterList+''','';'') zz WHERE zz.val=a.MeterNo) '

		--SELECT @v_condition

		DECLARE @V_Sort_1 VARCHAR(500), @V_Sort_2 VARCHAR(500), @V_Sort_3 VARCHAR(500)
		DECLARE @V_Sort_AD_1 VARCHAR(500), @V_Sort_AD_2 VARCHAR(500), @V_Sort_AD_3 VARCHAR(500)
		SET @V_Sort_1=(SELECT aa.val FROM dbo.SplitStringConvertToTable((SELECT a.val FROM dbo.SplitStringConvertToTable(@p_S_ParamOrder,';') a WHERE a.id=1),'|') aa WHERE aa.id=1)
		SET @V_Sort_AD_1=(SELECT aa.val FROM dbo.SplitStringConvertToTable((SELECT a.val FROM dbo.SplitStringConvertToTable(@p_S_ParamOrder,';') a WHERE a.id=1),'|') aa WHERE aa.id=2)
		SET @V_Sort_2=(SELECT aa.val FROM dbo.SplitStringConvertToTable((SELECT a.val FROM dbo.SplitStringConvertToTable(@p_S_ParamOrder,';') a WHERE a.id=2),'|') aa WHERE aa.id=1)
		SET @V_Sort_AD_2=(SELECT aa.val FROM dbo.SplitStringConvertToTable((SELECT a.val FROM dbo.SplitStringConvertToTable(@p_S_ParamOrder,';') a WHERE a.id=2),'|') aa WHERE aa.id=2)
		SET @V_Sort_3=(SELECT aa.val FROM dbo.SplitStringConvertToTable((SELECT a.val FROM dbo.SplitStringConvertToTable(@p_S_ParamOrder,';') a WHERE a.id=3),'|') aa WHERE aa.id=1)
		SET @V_Sort_AD_3=(SELECT aa.val FROM dbo.SplitStringConvertToTable((SELECT a.val FROM dbo.SplitStringConvertToTable(@p_S_ParamOrder,';') a WHERE a.id=3),'|') aa WHERE aa.id=2)
		
		SET @V_Sort = @V_Sort + (CASE WHEN @V_Sort_1 <> '' AND CHARINDEX(@V_Sort_1, @V_Sort) = 0 THEN @V_Sort_1 + ' ' + @V_Sort_AD_1 ELSE '' END)
		SET @V_Sort = @V_Sort + (CASE WHEN @V_Sort_2 <> '' AND CHARINDEX(@V_Sort_2, @V_Sort) = 0 THEN ', ' + @V_Sort_2 + ' ' + @V_Sort_AD_2 ELSE '' END)
		SET @V_Sort = @V_Sort + (CASE WHEN @V_Sort_3 <> '' AND CHARINDEX(@V_Sort_3, @V_Sort) = 0 THEN ', ' + @V_Sort_3 + ' ' + @V_Sort_AD_3 ELSE '' END)
		--SELECT @V_Condition, @V_Sort,@p_AV_StatusApproval,@V_BillNo,@V_TenantID,@p_S_ParamField

		IF @p_IncomeCode<>'TLC'
		BEGIN
			SET @V_SQL=
			'SELECT Nomor=ROW_NUMBER() OVER (ORDER BY '+@V_Sort+'), A.MeterNo, A.TenantID, TenantName=CASE WHEN a.LocationID=''L01'' THEN b.TradeName ELSE b.TenantName END, a.RateGroup, a.TotalAmount, ISNULL(a.BillNo,'''') BillNo, '+
			'ISNULL(a.ARBillNo,'''') ARBillNo, ISNULL((SELECT b.SendDate FROM PIP_T_H_Billing b WHERE b.CompanyID=a.CompanyID AND b.LocationID=a.LocationID AND b.BillNo=a.BillNo),CAST('''' AS SMALLDATETIME)) SendDate, '+
			'ISNULL(a.SendNo,'''') SendNo, ISNULL((SELECT swc.HomeCurrencyID FROM SysWebLocation swc WHERE swc.CompanyID=a.CompanyID AND swc.LocationID=a.LocationID),'''') CurrencyID, a.SuiteNo '+
			'FROM '+@m_TblCons+' a JOIN THD_M_GeneralInformation b ON a.CompanyID=b.CompanyID AND a.LocationID=b.LocationID AND a.TenantID=b.TenantID '+
			'WHERE a.CompanyID='''+@p_CompanyID+''' AND a.LocationID='''+@p_LocationID+''' '+
			'AND (('''+@p_SendNo+'''='''' AND a.[Status]=0 AND a.PrintCode=1) OR (a.SendNo='''+@p_SendNo+''' AND ISNULL(a.SendNo,'''')<>'''')) '+
			CASE WHEN @V_Condition <> '' THEN 'AND ' ELSE '' END + @V_Condition+ 
			' AND NOT EXISTS (SELECT * FROM SysWebCommonValue AS swcv CROSS APPLY dbo.SplitStringConvertToTable(swcv.[Description],'';'') aa '+
			'    WHERE swcv.CommonGroup=''SendUTLNotBilled'' AND swcv.AppID=''utl'' AND swcv.IsDelete=0 '+
			'    AND swcv.ID='''+@p_CompanyID+@p_LocationID+'tlc'+''' AND aa.val=a.TenantID) '+
			' order by '+@V_Sort
			PRINT @V_SQL
		END
		ELSE
		BEGIN
			SET @V_SQL=
			'SELECT Nomor=ROW_NUMBER() OVER (ORDER BY '+@V_Sort+'), a.* FROM '+
			'( '+
			'	SELECT d.PhoneNo MeterNo, h.TenantID, CASE WHEN h.LocationID=''L01'' THEN a.TradeName ELSE a.TenantName END TenantName, '''' RateGroup, (d.SubTotal+d.BeaAdmin) TotalAmount, '+CASE WHEN @p_SendNo<>'' THEN 'hh.BillNo' ELSE ''''' BillNo' END+', '+
			'	'+CASE WHEN @p_SendNo<>'' THEN 'h.BillNo' ELSE '''''' END +' ARBillNo, h.UpdateDate SendDate, h.SendNo, h.CurrencyID, '''' SuiteNo '+
			'	FROM AR_T_D_Billing_Phone d JOIN AR_T_H_Billing h ON h.KeyHD = d.KeyHD JOIN THD_M_GeneralInformation a ON a.CompanyID=h.CompanyID AND a.LocationID=h.LocationID AND a.TenantID=h.TenantID '+
			CASE WHEN @p_SendNo<>'' THEN
			'   JOIN PIP_T_H_Billing hh ON hh.CompanyID=h.CompanyID AND hh.LocationID=h.LocationID AND hh.ARBillNo=h.BillNo AND hh.Flag=h.Flag AND hh.IsSendUser=1 AND hh.SendNo='''+@p_SendNo+''''
			ELSE '' 
			END
			+
			'	WHERE h.Flag=''T'' AND h.CompanyID='''+@p_CompanyID+''' AND h.LocationID='''+@p_locationID+''' '+
			CASE WHEN @p_SendNo='' THEN
			'   AND h.SendNo='''' AND NOT EXISTS (SELECT * FROM PIP_T_H_Billing hh WHERE hh.CompanyID=h.CompanyID AND hh.LocationID=h.LocationID AND hh.ARBillNo=h.BillNo AND hh.Flag=h.Flag AND hh.IsSendUser=1) ' +
			'  and NOT EXISTS (SELECT * FROM SysWebCommonValue AS swcv CROSS APPLY dbo.SplitStringConvertToTable(swcv.[Description],'';'') aa ' +
			'   WHERE swcv.CommonGroup=''SendUTLNotBilled'' AND swcv.AppID=''utl'' AND swcv.IsDelete=0 ' +
			'   AND swcv.ID='''+@p_CompanyID+@p_LocationID+'tlc'+''' AND aa.val=h.TenantID) '
			ELSE
			''
			END +
			') a '+CASE WHEN @V_Condition<>'' THEN 'WHERE '+@V_Condition ELSE '' END+
			' order by '+@V_Sort
			--PRINT @V_SQL
		END
		IF @p_rsl<>''
			SET @p_rsl=@V_SQL
		ELSE	
			EXEC(@V_SQL)
		DROP TABLE #v_tbltenantlist
		DROP TABLE #v_tblmeternolist
		--PRINT @V_SQL
	END
	ELSE
	BEGIN
	IF @p_AV_UserType NOT IN ('VTLog')
	BEGIN
		DECLARE @V_wf_SeqNo MONEY    
 		SET @V_PeriodAppr=@p_S_ParamField

		SELECT  
		wf.* 
		INTO #CNDN_M_WorkFlow_tmp  
		FROM dbo.F_UTL_M_WorkFlow(@p_AppID, '2', 0, @p_UpdateUser, '1', 3) wf 
   

		SET @V_wf_SeqNo = (SELECT wf.SeqNo FROM #CNDN_M_WorkFlow_tmp wf WHERE wf.UserType = @p_AV_UserType)
	 
		--SET @V_Condition = @V_Condition + CASE WHEN @p_UpdateUser<>'' AND @p_AV_UserType='DH' THEN 
		--	' AND EXISTS (SELECT * FROM M_HRD_Employee AS mhe WHERE mhe.EmployeeID=a.EntryUser AND mhe.ParentEmployeeID='''+@p_UpdateUser+''') '
		--ELSE '' END 
		SET @V_Condition = @V_Condition +
		CASE WHEN @p_UpdateUser<>'' AND @p_AV_UserType IN ('DH','GM') AND NOT EXISTS (SELECT * FROM SysWebUserUserGroup AS swuug WHERE swuug.UserID=@p_UpdateUser AND swuug.UserGroupID='administrator') THEN 
			CASE WHEN @p_AV_UserType='DH' THEN 
				' AND EXISTS (SELECT * FROM M_HRD_Employee AS mhe WHERE mhe.EmployeeID=a.EntryUser AND mhe.ParentEmployeeID='''+@p_UpdateUser+''') '
			ELSE
				' AND EXISTS (SELECT x.* FROM [dbo].[F_UTL_M_WorkFlow] (''UTL1'',''2'', 0, a.EntryUser, ''1'',3) x WHERE x.UserType=''GM'' AND x.ListEmployeeID='''+@p_UpdateUser+''') '
			END 
		ELSE '' END 
		SET @V_Condition = @V_Condition + 
		(CASE
			WHEN @p_AV_StatusApproval = '2' THEN
				(  
					SELECT  
					(CASE   
						WHEN wf.UserType = 'USER' THEN   
							'AND a.IsSendUser = 1 ' 
						ELSE  
							'AND a.Is'+wf.UserType+'Approved=1 '+
							CASE WHEN wf.SeqNo = @V_wf_SeqNo THEN 'AND CONVERT(VARCHAR(6),a.'+wf.UserType+'ApprovedDate,112)='+LEFT(@V_PeriodAppr,6)+' ' ELSE '' END
					END)    
					FROM #CNDN_M_WorkFlow_tmp wf  
					WHERE wf.SeqNo <= @V_wf_SeqNo  
					FOR XML PATH('')  
				)
			WHEN @p_AV_StatusApproval = '3' THEN
				(  
					SELECT  
					(CASE   
						WHEN wf.UserType = 'USER' THEN   
							'AND a.IsSendUser = 0 ' 
						ELSE  
							'AND a.Is'+wf.UserType+'Approved=0 ' +
							(CASE 
								WHEN wf.SeqNo = @V_wf_SeqNo THEN 
									'AND a.'+wf.UserType+'ApprovedDate = a.UpdateDate '+
									'AND CONVERT(VARCHAR(6),a.'+wf.UserType+'ApprovedDate,112)='+LEFT(@V_PeriodAppr,6)+' ' 
								ELSE 
									''
								END) 
					END)    
					FROM #CNDN_M_WorkFlow_tmp wf  
					WHERE wf.SeqNo <= @V_wf_SeqNo  
					FOR XML PATH('')  
				)
			ELSE
				(  
					SELECT  
					(CASE   
						WHEN wf.UserType = 'USER' THEN   
							'AND a.IsSendUser = ' + (CASE WHEN wf.SeqNo = @V_wf_SeqNo THEN '0' ELSE '1' END) + ' ' 
						ELSE  
							'AND a.Is'+wf.UserType+'Approved=' + (CASE WHEN wf.SeqNo = @V_wf_SeqNo THEN '0' ELSE '1' END) + ' '  
					END)    
					FROM #CNDN_M_WorkFlow_tmp wf  
					WHERE wf.SeqNo <= @V_wf_SeqNo  
					FOR XML PATH('')  
				)
		END)
 
		DROP TABLE #CNDN_M_WorkFlow_tmp 
	END
	
	SET @V_SQL=
'SELECT * INTO #TRANSACTIONLOG FROM
(SELECT ptmt.keyhd, ROW_NUMBER() OVER (partition by ptmt.keyhd ORDER BY ptmt.LogDate DESC ) SeqNo, ptmt.LastStatusTransaction
FROM PIP_T_D_Billing_TransactionLog AS ptmt JOIN PIP_T_H_Billing a on a.keyhd=ptmt.keyhd AND a.flag IN (''U'',''T'')  
WHERE a.CompanyID='''+@p_CompanyID+''' AND a.LocationID='''+@p_LocationID+''' 
) a where a.seqno=1
SELECT a.*, ROW_NUMBER() OVER (PARTITION BY a.CompanyID, a.LocationID, a.SendNo ORDER BY a.KeyHD) Nomor 
INTO #BILLING FROM PIP_T_H_Billing a
WHERE a.flag IN (''U'',''T'') AND a.CompanyID='''+@p_CompanyID+''' AND a.LocationID='''+@p_LocationID+''' '+
@V_Condition +
' SELECT a.keyhd, a.SendNo, a.SendDate, a.TenantID, a.CurrencyID, swc.CompanyName, TenantName=CASE WHEN a.LocationID=''L01'' THEN tmg.TradeName ELSE tmg.TenantName END,
''<a href="" onclick="javascript:openWindow(''''''+''../SearchList_2.aspx?cd=136&cdn=LastStatusTransactionDetail&ctrlID=txt&srv=true&rvc=0&fvalue=&0=''+CAST(a.keyhd AS VARCHAR)+
'''''',''''LastStatusTransactionDetail'''', 800,500,''''no'''',''''yes'''');return false;" title="click here to LastStatusTransaction Detail">''+
ISNULL((SELECT LastStatusTransaction FROM #TRANSACTIONLOG aa WHERE aa.keyhd=a.keyhd),'''')+''</a>'' LastStatusTransaction,
[Description]=(SELECT aa.Description1+'' ''+aa.Description2 FROM PIP_T_D_Billing aa WHERE aa.KeyHD=a.KeyHD),
IncomeCode=(SELECT aa.IncomeCode FROM PIP_T_D_Billing aa WHERE aa.KeyHD=a.KeyHD),
TotalAmount=(SELECT SUM(aa.TotalAmount) FROM PIP_T_H_Billing aa WHERE aa.CompanyID=a.CompanyID AND aa.LocationID=a.LocationID AND aa.SendNo=a.SendNo AND aa.Flag=a.Flag)
FROM PIP_T_H_Billing a JOIN THD_M_GeneralInformation tmg ON tmg.CompanyID=a.CompanyID AND tmg.LocationID=a.LocationID AND tmg.TenantID=a.TenantID
JOIN #BILLING bb on a.keyhd=bb.keyhd AND bb.nomor=1
JOIN syswebcompany swc on swc.CompanyID=a.CompanyID 
Order By A.SendNo DROP TABLE #BILLING DROP TABLE #TRANSACTIONLOG'

		--PRINT @V_SQL
	EXEC (@V_SQL)		
		
	END
	

END
--IF @p_Tipe='1' 
--BEGIN
--	IF @p_rsl=''
--		SELECT 
--		@p_Tipe AS p_Tipe, 
--		@p_KeyHD AS p_KeyHD, 
--		@p_SendNo AS p_SendNo, 
--		@V_ErrMsg AS ErrMsg, @V_ErrType AS ErrType, @V_FinalApproved AS FinalApproved, @p_IncomeCode AS p_IncomeCode
--	ELSE
--		SET @p_rsl='KeyHD='+CAST(@p_KeyHD AS VARCHAR)+';SendNo='+@p_SendNo+';ErrMsg='+@V_ErrMsg+';ErrType='+@V_ErrType+';FinalApproved='+@V_FinalApproved+';IncomeCode='+@p_IncomeCode
--END
IF @p_IsBeginTrans = 1
BEGIN
	COMMIT TRANSACTION @TransName
END

-- rollback
--SELECT * FROM ar_t_d_billing d JOIN ar_t_h_billing h ON h.KeyHD = d.KeyHD WHERE h.SendNo='2025030003' ORDER BY h.BillNo
