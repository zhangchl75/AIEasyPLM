-- CHNGOBJ 表 ACLN 列配置初始化
-- 中文名来源于表 COMMENT + 已有 ACLN 同名字段

INSERT INTO `acln` (`ID`, `tablename`, `columnname`, `chname`, `enname`, `displayindex`, `colwidth`, `isvisable`, `isreadonly`, `IsNotNull`, `IsNeed`, `isfix`, `RuleDisplay`, `ResultDisplay`, `IsKey`, `IsPrice`, `RuleNo`, `defaultValue`) VALUES
(UUID(), 'CHNGOBJ', 'Id',               '主键自增ID',     'ID',                   1,   60, 1, 1, 0, 1, 0, 1, 1, 0, 0, NULL, NULL),
(UUID(), 'CHNGOBJ', 'CHNGId',           '变更单主表ID',    'Change ID',            2,   80, 0, 1, 1, 0, 0, 1, 1, 0, 0, NULL, NULL),
(UUID(), 'CHNGOBJ', 'ObjectClass',      '对象分类',       'Object Class',         3,  100, 1, 0, 1, 0, 0, 1, 1, 0, 0, NULL, NULL),
(UUID(), 'CHNGOBJ', 'ObjectId',         '对象ID',         'Object ID',            4,   80, 1, 0, 1, 0, 0, 1, 1, 0, 0, NULL, NULL),
(UUID(), 'CHNGOBJ', 'ObjectVer',        '对象版本',       'Object Version',       5,   90, 1, 1, 0, 0, 0, 1, 1, 0, 0, NULL, 'A1.0'),
(UUID(), 'CHNGOBJ', 'ObjectDirId',      '对象存储位置ID',  'Object Dir ID',        6,  100, 0, 0, 0, 0, 0, 1, 1, 0, 0, NULL, NULL),
(UUID(), 'CHNGOBJ', 'ObjectChangeDesc', '变更描述',       'Change Description',   7,  160, 1, 0, 0, 0, 0, 1, 1, 0, 0, NULL, NULL),
(UUID(), 'CHNGOBJ', 'ResultState',      '变更完成后状态',  'Result State',         8,  110, 1, 0, 0, 0, 0, 1, 1, 0, 0, NULL, NULL),
(UUID(), 'CHNGOBJ', 'Creator',          '创建人',         'Creator',              9,  100, 1, 1, 1, 0, 0, 1, 1, 0, 0, NULL, NULL),
(UUID(), 'CHNGOBJ', 'CreateDate',       '创建时间',       'Create Date',         10,  120, 1, 1, 0, 0, 0, 1, 1, 0, 0, NULL, NULL),
(UUID(), 'CHNGOBJ', 'Remark',           '备注',           'Remark',              11,  200, 1, 0, 0, 0, 0, 1, 1, 0, 0, NULL, NULL);
