-- PLOG 操作日志表 ACLN 配置

INSERT INTO ACLN (ID, tableName, columnname, chname, isvisable, isreadonly, IsNotNull, IsNeed, displayindex, colwidth, defaultValue) VALUES
('PLOG Id',              'PLOG', 'Id',              'ID',              0, 1, 0, 1, 0,  80,  NULL),
('PLOG Account',         'PLOG', 'Account',         '操作账号',        1, 0, 0, 0, 1,  100, NULL),
('PLOG OperationTime',   'PLOG', 'OperationTime',   '操作时间',        1, 0, 0, 0, 2,  150, NULL),
('PLOG OperationType',   'PLOG', 'OperationType',   '操作类型',        1, 0, 0, 0, 3,  120, NULL),
('PLOG OperationDesc',   'PLOG', 'OperationDesc',   '操作说明',        1, 0, 0, 0, 4,  200, NULL),
('PLOG OperationObject', 'PLOG', 'OperationObject', '操作对象',        1, 0, 0, 0, 5,  200, NULL),
('PLOG ObjectClass',     'PLOG', 'ObjectClass',     '对象类型',        0, 0, 0, 0, 6,  100, NULL),
('PLOG ComputerName',    'PLOG', 'ComputerName',    '计算机名',        0, 0, 0, 0, 7,  120, NULL),
('PLOG IPAdress',        'PLOG', 'IPAdress',        'IP地址',          0, 0, 0, 0, 8,  120, NULL),
('PLOG MACAdress',       'PLOG', 'MACAdress',       'MAC地址',         0, 0, 0, 0, 9,  120, NULL),
('PLOG Remark',          'PLOG', 'Remark',          '备注',            0, 0, 0, 0, 10, 200, NULL);
