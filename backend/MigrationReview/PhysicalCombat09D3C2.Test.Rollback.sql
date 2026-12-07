-- REVIEW SOURCE ONLY. NOT EXECUTED. Separate owner authorization and quiescent clients required.
-- Refuses to destroy any V3/draft content, references or operation receipts.
\set ON_ERROR_STOP on
BEGIN;
SET LOCAL search_path=pg_catalog,public;
SET LOCAL lock_timeout='8s';
SET LOCAL statement_timeout='30s';
DO $$ BEGIN
 IF current_setting('server_version_num')::integer NOT BETWEEN 180000 AND 189999
 OR current_database()<>'ashenfall_09b3_test' OR current_user<>'postgres' OR inet_server_port()<>5432
 OR inet_server_addr() IS NULL OR inet_server_addr() NOT IN ('127.0.0.1'::inet,'::1'::inet)
 OR (SELECT system_identifier::text FROM pg_control_system())<>'7708337984335018212'
 THEN RAISE EXCEPTION 'Physical rollback identity mismatch'; END IF;
 IF to_regclass('public.physical_combat_schema_review') IS NULL THEN RAISE EXCEPTION 'Missing reviewed migration marker'; END IF;
 IF (SELECT count(*) FROM public.physical_combat_schema_review WHERE migration_key='09D.3C.2.physical.v1')<>1
 OR (SELECT count(*) FROM public.physical_combat_schema_review)<>1 THEN RAISE EXCEPTION 'Unexpected migration marker'; END IF;
END $$;
-- Expected identities derived from InitialRpgCatalog, CharacterPersistence09C2A1 and transition SQL.
DO $$ BEGIN
 -- Refresh cached statistics before every quiescence observation in this transaction.
 PERFORM pg_stat_clear_snapshot();
 IF EXISTS(SELECT 1 FROM pg_stat_activity WHERE datname=current_database() AND pid<>pg_backend_pid())
 THEN RAISE EXCEPTION 'Unexpected database session: quiescence required'; END IF;
 IF EXISTS(SELECT 1 FROM (VALUES
 ('catalog_releases','catalog_release_guard','catalog_guard_release',31),
 ('character_classes','character_class_catalog_guard','catalog_guard_definition',31),
 ('enemy_definitions','enemy_definition_catalog_guard','catalog_guard_definition',31),
 ('item_definitions','item_definition_catalog_guard','catalog_guard_definition',31),
 ('class_level_rules','class_level_rule_catalog_guard','catalog_guard_derived_definition',31),
 ('item_stat_modifiers','item_modifier_catalog_guard','catalog_guard_derived_definition',31),
 ('player_characters','character_mutation_guard','character_guard_mutation',23),
 ('owned_items','owned_item_mutation_guard','owned_item_guard_mutation',31),
 ('character_equipment','equipment_mutation_guard','equipment_guard_mutation',23),
 ('catalog_v2_manifest','catalog_v2_manifest_guard','catalog_guard_v2_manifest',31),
 ('catalog_class_successors','catalog_class_successor_guard','catalog_guard_class_successor',31),
 ('catalog_item_successors','catalog_item_successor_guard','catalog_guard_item_successor',31)
 ) AS e(table_name,trigger_name,function_name,event_type)
 WHERE NOT EXISTS(SELECT 1 FROM pg_trigger t JOIN pg_class c ON c.oid=t.tgrelid
 JOIN pg_namespace n ON n.oid=c.relnamespace JOIN pg_proc p ON p.oid=t.tgfoid
 JOIN pg_namespace f ON f.oid=p.pronamespace
 WHERE n.nspname='public' AND c.relname=e.table_name AND t.tgname=e.trigger_name
 AND f.nspname='public' AND p.proname=e.function_name AND p.pronargs=0
 AND p.prorettype='trigger'::regtype AND NOT t.tgisinternal AND t.tgenabled='O'
 AND t.tgtype=e.event_type AND t.tgconstraint=0 AND t.tgqual IS NULL
 AND t.tgnargs=0 AND t.tgattr::text=''))
 THEN RAISE EXCEPTION 'Required guard identity/events mismatch'; END IF;
 IF NOT EXISTS(SELECT 1 FROM pg_index i JOIN pg_class c ON c.oid=i.indrelid
 JOIN pg_namespace n ON n.oid=c.relnamespace JOIN pg_attribute a ON a.attrelid=c.oid AND a.attname='status'
 WHERE i.indexrelid=to_regclass('public.catalog_one_published') AND n.nspname='public' AND c.relname='catalog_releases'
 AND i.indisunique AND i.indisvalid AND i.indisready AND i.indnkeyatts=1 AND i.indnatts=1
 AND i.indexprs IS NULL AND i.indkey::text=a.attnum::text
 AND pg_get_expr(i.indpred,i.indrelid)='(status = ''published''::text)')
 THEN RAISE EXCEPTION 'Published index definition mismatch'; END IF;
 IF EXISTS(SELECT 1 FROM pg_roles r WHERE r.rolname IN ('ashenfall_app','ashenfall_publisher')
 AND (r.rolsuper OR r.rolcreatedb OR r.rolcreaterole OR r.rolreplication OR r.rolbypassrls OR NOT r.rolcanlogin))
 OR (SELECT count(*) FROM pg_roles WHERE rolname IN ('ashenfall_app','ashenfall_publisher'))<>2
 OR EXISTS(SELECT 1 FROM pg_roles r CROSS JOIN (VALUES('ashenfall_app'),('ashenfall_publisher')) s(role_name)
 WHERE r.rolname<>s.role_name AND pg_has_role(s.role_name,r.oid,'MEMBER'))
 THEN RAISE EXCEPTION 'Unexpected role flags or inherited membership'; END IF;
 IF has_schema_privilege('ashenfall_app','public','CREATE') OR has_schema_privilege('ashenfall_publisher','public','CREATE')
 OR EXISTS(SELECT 1 FROM pg_namespace n CROSS JOIN LATERAL aclexplode(coalesce(n.nspacl,acldefault('n',n.nspowner))) a
 WHERE n.nspname='public' AND a.grantee=0 AND a.privilege_type='CREATE')
 THEN RAISE EXCEPTION 'Unexpected schema creation privilege'; END IF;
END $$;
SELECT pg_advisory_xact_lock(1095977030,1128354865);
-- Recheck after publication serialization, immediately before table locks/DDL.
DO $$ BEGIN
 -- Refresh cached statistics before every quiescence observation in this transaction.
 PERFORM pg_stat_clear_snapshot();
 IF EXISTS(SELECT 1 FROM pg_stat_activity WHERE datname=current_database() AND pid<>pg_backend_pid())
 THEN RAISE EXCEPTION 'Unexpected database session after publication lock'; END IF;
END $$;
LOCK TABLE public.catalog_releases,public.catalog_v2_manifest,public.item_combat_timing,public.catalog_combat_rules IN ACCESS EXCLUSIVE MODE;
DO $$ BEGIN
 IF EXISTS(SELECT 1 FROM public.catalog_v2_manifest WHERE hash_format='ASHENFALL-CATALOG-CONTENT-V3')
 OR EXISTS(SELECT 1 FROM public.item_combat_timing) OR EXISTS(SELECT 1 FROM public.catalog_combat_rules)
 THEN RAISE EXCEPTION 'V3 content exists: retain schema; restore through a new reviewed release'; END IF;
END $$;
DROP TRIGGER item_combat_timing_guard ON public.item_combat_timing;
DROP TRIGGER catalog_combat_rules_guard ON public.catalog_combat_rules;
DROP TABLE public.item_combat_timing;
DROP TABLE public.catalog_combat_rules;
DROP FUNCTION public.catalog_guard_physical_definition();
DROP TABLE public.physical_combat_schema_review;
ALTER TABLE public.catalog_v2_manifest DROP CONSTRAINT catalog_v2_manifest_hash_format_check;
ALTER TABLE public.catalog_v2_manifest ADD CONSTRAINT catalog_v2_manifest_hash_format_check CHECK(hash_format='ASHENFALL-CATALOG-CONTENT-V2');
COMMIT;
