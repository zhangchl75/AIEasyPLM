-- PLOGOBJ 操作日志对象明细表 ACLN 配置

INSERT INTO ACLN (ID, tableName, columnname, chname, isvisable, isreadonly, IsNotNull, IsNeed, displayindex, colwidth, defaultValue) VALUES
('PLOGOBJ Id',           'PLOGOBJ', 'Id',           'ID',              0, 1, 0, 1, 0, 80,  NULL),
('PLOGOBJ LogId',        'PLOGOBJ', 'LogId',        '日志ID',          1, 0, 0, 0, 1, 100, NULL),
('PLOGOBJ ObjectId',     'PLOGOBJ', 'ObjectId',     '对象ID',          1, 0, 0, 0, 2, 100, NULL),
('PLOGOBJ ObjectClass',  'PLOGOBJ', 'ObjectClass',  '对象类型',        1, 0, 0, 0, 3, 100, NULL),
('PLOGOBJ Remark',       'PLOGOBJ', 'Remark',       '备注',            1, 0, 0, 0, 4, 200, NULL);
