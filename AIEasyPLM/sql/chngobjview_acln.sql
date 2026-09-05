-- CHNGOBJVIEW 视图 ACLN 列配置初始化
-- 中文名参照 ACLN 中 PDDIROBJVIEW、CHNG 等表同名字段

INSERT INTO `acln` (`ID`, `tablename`, `columnname`, `chname`, `enname`, `displayindex`, `colwidth`, `isvisable`, `isreadonly`, `IsNotNull`, `IsNeed`, `isfix`, `RuleDisplay`, `ResultDisplay`, `IsKey`, `IsPrice`, `RuleNo`, `defaultValue`) VALUES
(UUID(), 'CHNGOBJVIEW', 'Id',           'ID',            'ID',              1,   60, 1, 1, 0, 0, 0, 1, 1, 0, 0, NULL, NULL),
(UUID(), 'CHNGOBJVIEW', 'CHNGId',       '变更单ID',       'Change ID',        2,   80, 0, 1, 0, 0, 0, 1, 1, 0, 0, NULL, NULL),
(UUID(), 'CHNGOBJVIEW', 'ObjectClass',  '对象类型',       'Object Class',    3,  100, 1, 0, 0, 0, 0, 1, 1, 0, 0, NULL, NULL),
(UUID(), 'CHNGOBJVIEW', 'ObjectId',     '对象ID',         'Object ID',        4,   80, 1, 0, 0, 0, 0, 1, 1, 0, 0, NULL, NULL),
(UUID(), 'CHNGOBJVIEW', 'ObjectCode',   '对象编码',       'Object Code',      5,  140, 1, 0, 0, 0, 0, 1, 1, 0, 0, NULL, NULL),
(UUID(), 'CHNGOBJVIEW', 'ObjectName',   '对象名称',       'Object Name',      6,  180, 1, 0, 0, 0, 0, 1, 1, 0, 0, NULL, NULL),
(UUID(), 'CHNGOBJVIEW', 'ObjectType',   '对象分类',       'Object Type',      7,  120, 1, 0, 0, 0, 0, 1, 1, 0, 0, NULL, NULL),
(UUID(), 'CHNGOBJVIEW', 'ObjectVer',    '对象版本',       'Object Version',   8,   90, 1, 0, 0, 0, 0, 1, 1, 0, 0, NULL, NULL),
(UUID(), 'CHNGOBJVIEW', 'ObjectChangeDesc', '变更描述',    'Change Desc',      9,  160, 1, 0, 0, 0, 0, 1, 1, 0, 0, NULL, NULL),
(UUID(), 'CHNGOBJVIEW', 'ResultState',  '完成后状态',     'Result State',    10,  110, 1, 0, 0, 0, 0, 1, 1, 0, 0, NULL, NULL),
(UUID(), 'CHNGOBJVIEW', 'State',        '状态',           'State',           11,  100, 1, 0, 0, 0, 0, 1, 1, 0, 0, NULL, NULL),
(UUID(), 'CHNGOBJVIEW', 'LastVersion',  '最新版本',       'Last Version',    12,   90, 0, 0, 0, 0, 0, 1, 1, 0, 0, NULL, NULL),
(UUID(), 'CHNGOBJVIEW', 'CheckoutStatus','检出状态',      'Checkout Status', 13,   90, 1, 0, 0, 0, 0, 1, 1, 0, 0, NULL, NULL),
(UUID(), 'CHNGOBJVIEW', 'ObjectDirId',  '对象存放位置ID', 'Object Dir ID',   14,  100, 0, 0, 0, 0, 0, 1, 1, 0, 0, NULL, NULL),
(UUID(), 'CHNGOBJVIEW', 'ObjectDirCode','存放位置',       'Dir Code',        15,  120, 0, 0, 0, 0, 0, 1, 1, 0, 0, NULL, NULL),
(UUID(), 'CHNGOBJVIEW', 'Owner',        '所有人',         'Owner',           16,  100, 0, 0, 0, 0, 0, 1, 1, 0, 0, NULL, NULL),
(UUID(), 'CHNGOBJVIEW', 'Creator',      '创建人',         'Creator',         17,  100, 1, 0, 0, 0, 0, 1, 1, 0, 0, NULL, NULL),
(UUID(), 'CHNGOBJVIEW', 'CreateDate',   '创建日期',       'Create Date',     18,  120, 1, 0, 0, 0, 0, 1, 1, 0, 0, NULL, NULL),
(UUID(), 'CHNGOBJVIEW', 'Updator',      '更新人',         'Updator',         19,  100, 0, 0, 0, 0, 0, 1, 1, 0, 0, NULL, NULL),
(UUID(), 'CHNGOBJVIEW', 'UpdateDate',   '更新日期',       'Update Date',     20,  120, 0, 0, 0, 0, 0, 1, 1, 0, 0, NULL, NULL),
(UUID(), 'CHNGOBJVIEW', 'Remark',       '备注',           'Remark',          21,  200, 1, 0, 0, 0, 0, 1, 1, 0, 0, NULL, NULL),
(UUID(), 'CHNGOBJVIEW', 'ObjectRemark', '对象备注',       'Object Remark',   22,  200, 0, 0, 0, 0, 0, 1, 1, 0, 0, NULL, NULL);
