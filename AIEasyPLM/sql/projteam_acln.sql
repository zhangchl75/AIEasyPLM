-- PROJTEAM 项目团队成员表 ACLN 列配置
INSERT INTO `ACLN` (`ID`, `tablename`, `columnname`, `chname`, `isvisable`, `displayindex`, `colwidth`, `isfix`, `isreadonly`, `RuleNo`, `RuleDisplay`, `ResultDisplay`, `IsNeed`, `IsNotNull`, `IsKey`, `IsHead`, `IsSum`, `IsChange`, `DefaultValue`) VALUES
('PROJTEAM Account', 'PROJTEAM', 'Account', '人员账号', 1, 1, 120, 0, 0, NULL, 1, 1, 1, 1, NULL, 0, 0, 0, NULL),
('PROJTEAM ProjectRole', 'PROJTEAM', 'ProjectRole', '项目角色', 1, 2, 140, 0, 0, NULL, 1, 1, 0, 0, NULL, 0, 0, 0, NULL),
('PROJTEAM Creator', 'PROJTEAM', 'Creator', '创建人', 1, 3, 100, 0, 1, NULL, 1, 1, 0, 0, NULL, 0, 0, 0, NULL),
('PROJTEAM CreateDate', 'PROJTEAM', 'CreateDate', '创建时间', 1, 4, 140, 0, 1, NULL, 1, 1, 0, 0, NULL, 0, 0, 0, NULL),
('PROJTEAM Remak', 'PROJTEAM', 'Remak', '备注', 0, 5, 200, 0, 0, NULL, 1, 1, 0, 0, NULL, 0, 0, 0, NULL);
