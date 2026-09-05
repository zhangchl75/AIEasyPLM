-- 简单值集 ADICS ACLN 列配置（PostgreSQL，手动执行）

INSERT INTO acln ("ID", "tablename", "columnname", "chname", "isvisable", "displayindex", "colwidth", "isfix", "isreadonly", "RuleNo", "RuleDisplay", "ResultDisplay", "IsNeed", "IsNotNull", "IsKey", "IsHead", "IsSum", "IsChange") VALUES
('ADICS Id',       'ADICS', 'Id',       'ID',      true, 1,  80, false, true,  0, false, false, false, false, true,  false, false, false),
('ADICS DicName',  'ADICS', 'DicName',  '值集名称', true, 2, 150, false, false, 0, false, false, true,  true,  false, false, false, false),
('ADICS DicClass', 'ADICS', 'DicClass', '值集分类', true, 3, 150, false, false, 0, false, false, true,  true,  false, false, false, false),
('ADICS Remark',   'ADICS', 'Remark',   '备注',     true, 4, 200, false, false, 0, false, false, false, false, false, false, false, false)
ON CONFLICT ("ID") DO NOTHING;
