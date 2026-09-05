-- CHNG 表 ACLN 列配置初始化
-- 变更单主表字段

INSERT INTO `acln` (`ID`, `tablename`, `columnname`, `chname`, `enname`, `displayindex`, `colwidth`, `isvisable`, `isreadonly`, `IsNotNull`, `IsNeed`, `isfix`, `RuleDisplay`, `ResultDisplay`, `IsKey`, `IsPrice`, `RuleNo`, `defaultValue`) VALUES
(UUID(), 'CHNG', 'ChangeCode', '变更单号', 'Change Code', 1, 160, 1, 1, 1, 1, 0, 1, 1, 0, 0, NULL, NULL),
(UUID(), 'CHNG', 'ChangeName', '变更名称', 'Change Name', 2, 180, 1, 0, 1, 1, 0, 1, 1, 0, 0, NULL, NULL),
(UUID(), 'CHNG', 'ChangeDesc', '变更简述', 'Change Description', 3, 200, 1, 0, 0, 0, 0, 1, 1, 0, 0, NULL, NULL),
(UUID(), 'CHNG', 'ChangeCauseType', '变更原因类型', 'Change Cause Type', 4, 130, 1, 0, 1, 1, 0, 1, 1, 0, 0, NULL, 'PDM_CHANGECAUSE_TYPE1'),
(UUID(), 'CHNG', 'ChangeType', '变更类型', 'Change Type', 5, 130, 1, 0, 1, 1, 0, 1, 1, 0, 0, NULL, 'PDM_CHANGE_TYPE1'),
(UUID(), 'CHNG', 'ChangeLevel', '变更等级', 'Change Level', 6, 120, 1, 0, 1, 1, 0, 1, 1, 0, 0, NULL, 'PDM_CHANGELEVEL_TYPE3'),
(UUID(), 'CHNG', 'ChangePerson', '变更申请人', 'Change Applicant', 7, 120, 1, 0, 1, 0, 0, 1, 1, 0, 0, NULL, NULL),
(UUID(), 'CHNG', 'DutyPerson', '责任人', 'Responsible Person', 8, 120, 1, 0, 1, 0, 0, 1, 1, 0, 0, NULL, NULL),
(UUID(), 'CHNG', 'StartDate', '起始时间', 'Start Date', 9, 120, 1, 0, 1, 0, 0, 1, 1, 0, 0, NULL, NULL),
(UUID(), 'CHNG', 'EndDate', '结束时间', 'End Date', 10, 120, 1, 0, 1, 0, 0, 1, 1, 0, 0, NULL, NULL),
(UUID(), 'CHNG', 'ChangePosition', '变更部位', 'Change Position', 11, 130, 0, 0, 0, 0, 0, 1, 1, 0, 0, NULL, NULL),
(UUID(), 'CHNG', 'FlowCode', '关联流程编码', 'Flow Code', 12, 150, 0, 1, 0, 0, 0, 1, 1, 0, 0, NULL, NULL),
(UUID(), 'CHNG', 'State', '状态', 'State', 13, 100, 1, 0, 0, 0, 0, 1, 1, 0, 0, NULL, 'PDM_STATE1'),
(UUID(), 'CHNG', 'IsComplete', '是否已完成', 'Is Complete', 14, 110, 1, 0, 0, 0, 0, 1, 1, 0, 0, NULL, NULL),
(UUID(), 'CHNG', 'Creator', '创建人', 'Creator', 15, 100, 1, 1, 0, 0, 0, 1, 1, 0, 0, NULL, NULL),
(UUID(), 'CHNG', 'CreateDate', '创建时间', 'Create Date', 16, 120, 1, 1, 0, 0, 0, 1, 1, 0, 0, NULL, NULL),
(UUID(), 'CHNG', 'Remark', '备注', 'Remark', 17, 200, 1, 0, 0, 0, 0, 1, 1, 0, 0, NULL, NULL),
(UUID(), 'CHNG', 'ChangeResult', '变更结果', 'Change Result', 18, 150, 0, 0, 0, 0, 0, 1, 1, 0, 0, NULL, NULL),
(UUID(), 'CHNG', 'DirCode', '存放位置', 'Directory Code', 19, 130, 0, 0, 0, 0, 0, 1, 1, 0, 0, NULL, NULL);
