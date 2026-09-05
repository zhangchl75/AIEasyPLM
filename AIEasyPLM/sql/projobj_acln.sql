-- PROJOBJ 项目关联对象表 ACLN 列配置
INSERT INTO `ACLN` (`ID`, `tablename`, `columnname`, `chname`, `isvisable`, `displayindex`, `colwidth`, `isfix`, `isreadonly`, `RuleNo`, `RuleDisplay`, `ResultDisplay`, `IsNeed`, `IsNotNull`, `IsKey`, `IsHead`, `IsSum`, `IsChange`, `DefaultValue`) VALUES
('PROJOBJ ObjectClass', 'PROJOBJ', 'ObjectClass', '对象类型', 1, 1, 120, 0, 0, NULL, 1, 1, 1, 1, NULL, 0, 0, 0, NULL),
('PROJOBJ ObjectId', 'PROJOBJ', 'ObjectId', '对象ID', 1, 2, 100, 0, 0, NULL, 1, 1, 1, 1, NULL, 0, 0, 0, NULL),
('PROJOBJ ObjectVer', 'PROJOBJ', 'ObjectVer', '对象版本', 1, 3, 100, 0, 0, NULL, 1, 1, 0, 0, NULL, 0, 0, 0, NULL),
('PROJOBJ ObjectDesc', 'PROJOBJ', 'ObjectDesc', '对象说明', 1, 4, 180, 0, 0, NULL, 1, 1, 0, 0, NULL, 0, 0, 0, NULL),
('PROJOBJ ResultState', 'PROJOBJ', 'ResultState', '结果状态', 1, 5, 120, 0, 0, NULL, 1, 1, 0, 0, NULL, 0, 0, 0, NULL),
('PROJOBJ ObjectDirId', 'PROJOBJ', 'ObjectDirId', '工作位置ID', 0, 6, 100, 0, 0, NULL, 1, 1, 0, 0, NULL, 0, 0, 0, NULL),
('PROJOBJ Creator', 'PROJOBJ', 'Creator', '创建人', 1, 7, 100, 0, 1, NULL, 1, 1, 0, 0, NULL, 0, 0, 0, NULL),
('PROJOBJ CreateDate', 'PROJOBJ', 'CreateDate', '创建时间', 1, 8, 140, 0, 1, NULL, 1, 1, 0, 0, NULL, 0, 0, 0, NULL),
('PROJOBJ Remark', 'PROJOBJ', 'Remark', '备注', 0, 9, 200, 0, 0, NULL, 1, 1, 0, 0, NULL, 0, 0, 0, NULL);
