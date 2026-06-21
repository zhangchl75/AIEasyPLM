-- pversionview 版本历史视图 ACLN 配置
-- PDMVE+PDMAT UNION PDDVE+PDDFL

INSERT INTO ACLN (ID, tableName, columnname, chname, isvisable, isreadonly, IsNotNull, IsNeed, displayindex, colwidth, defaultValue) VALUES
('pversionview ObjectCode',      'pversionview', 'ObjectCode',      '对象编码',        1, 0, 0, 0, 1,  120, NULL),
('pversionview ObjectName',      'pversionview', 'ObjectName',      '对象名称',        1, 0, 0, 0, 2,  200, NULL),
('pversionview CheckoutStatus',  'pversionview', 'CheckoutStatus',  '检出状态',        1, 0, 0, 0, 3,  100, NULL),
('pversionview ObjectClass',     'pversionview', 'ObjectClass',     '对象类型',        1, 0, 0, 0, 4,  100, NULL),
('pversionview ObjectId',        'pversionview', 'ObjectId',        '对象ID',          0, 0, 0, 0, 5,  80,  NULL),
('pversionview Version',         'pversionview', 'Version',         '版本号',          1, 0, 0, 0, 6,  100, NULL),
('pversionview State',           'pversionview', 'State',           '状态',            1, 0, 0, 0, 7,  100, NULL),
('pversionview CreateDate',      'pversionview', 'CreateDate',      '创建日期',        1, 0, 0, 0, 8,  120, NULL),
('pversionview Creator',         'pversionview', 'Creator',         '创建人',          1, 0, 0, 0, 9,  100, NULL),
('pversionview ThumbnailId',     'pversionview', 'ThumbnailId',     '缩略图ID',        0, 0, 0, 0, 10, 100, NULL),
('pversionview Remark',          'pversionview', 'Remark',          '备注',            0, 0, 0, 0, 11, 200, NULL);
