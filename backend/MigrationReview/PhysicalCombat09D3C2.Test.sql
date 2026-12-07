-- Reviewed isolated migration. Execute only under explicit C.3B authorization.
-- Additive isolated-test migration; no historical content, characters or receipts are updated.
\set ON_ERROR_STOP on
BEGIN;
SET LOCAL search_path=pg_catalog,public;
SET LOCAL lock_timeout='8s';
SET LOCAL statement_timeout='30s';
DO $$ BEGIN
 IF current_setting('server_version_num')::integer NOT BETWEEN 180000 AND 189999
 OR current_database()<>'ashenfall_09b3_test' OR current_user<>'postgres'
 OR inet_server_port()<>5432 OR inet_server_addr() IS NULL
 OR NOT (inet_server_addr() IN ('127.0.0.1'::inet,'::1'::inet))
 OR (SELECT system_identifier::text FROM pg_control_system())<>'7708337984335018212'
 THEN RAISE EXCEPTION 'Physical combat isolated identity preflight failed'; END IF;
 IF to_regclass('public.catalog_v2_manifest') IS NULL
 OR to_regclass('public.item_combat_timing') IS NOT NULL
 OR to_regclass('public.catalog_combat_rules') IS NOT NULL
 OR to_regclass('public.physical_combat_schema_review') IS NOT NULL
 OR to_regclass('public.equipment_operation_receipts') IS NULL
 THEN RAISE EXCEPTION 'Unexpected physical schema state'; END IF;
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
LOCK TABLE public.catalog_releases,public.item_definitions,public.catalog_v2_manifest IN SHARE ROW EXCLUSIVE MODE;
-- Reuse the existing manifest gate: old readers reject the explicit V3 discriminator.
ALTER TABLE public.catalog_v2_manifest DROP CONSTRAINT catalog_v2_manifest_hash_format_check;
ALTER TABLE public.catalog_v2_manifest ADD CONSTRAINT catalog_v2_manifest_hash_format_check
 CHECK(hash_format IN ('ASHENFALL-CATALOG-CONTENT-V2','ASHENFALL-CATALOG-CONTENT-V3'));
CREATE TABLE public.catalog_combat_rules(
 release_id uuid PRIMARY KEY REFERENCES public.catalog_releases(id) ON DELETE RESTRICT,
 ruleset_version integer NOT NULL CHECK(ruleset_version=2),
 -- Unconstrained numeric plus CHECK rejects excessive precision instead of silently rounding it on assignment.
 mitigation_k numeric NOT NULL CHECK(mitigation_k BETWEEN 1 AND 1000000 AND mitigation_k=round(mitigation_k,4))
);
CREATE TABLE public.item_combat_timing(
 item_definition_id uuid PRIMARY KEY REFERENCES public.item_definitions(id) ON DELETE RESTRICT,
 attack_cycle_ms integer NOT NULL CHECK(attack_cycle_ms BETWEEN 170 AND 17000),
 impact_ms integer NOT NULL CHECK(impact_ms BETWEEN 94 AND 9400 AND attack_cycle_ms-impact_ms BETWEEN 76 AND 7600)
);
CREATE FUNCTION public.catalog_guard_physical_definition() RETURNS trigger LANGUAGE plpgsql SET search_path=pg_catalog,public AS $$
DECLARE release_id_value uuid; release_status text;
BEGIN
 IF TG_TABLE_NAME='catalog_combat_rules' THEN
  IF TG_OP='DELETE' THEN release_id_value:=OLD.release_id; ELSE release_id_value:=NEW.release_id; END IF;
  IF TG_OP='UPDATE' AND OLD.release_id<>NEW.release_id THEN RAISE EXCEPTION 'Physical rule identity immutable'; END IF;
 ELSE
  IF TG_OP='DELETE' THEN
   SELECT catalog_release_id INTO release_id_value FROM public.item_definitions WHERE id=OLD.item_definition_id;
  ELSE
   SELECT catalog_release_id INTO release_id_value FROM public.item_definitions WHERE id=NEW.item_definition_id AND category='weapon';
  END IF;
  IF TG_OP='UPDATE' AND OLD.item_definition_id<>NEW.item_definition_id THEN RAISE EXCEPTION 'Weapon timing identity immutable'; END IF;
 END IF;
 SELECT status INTO release_status FROM public.catalog_releases WHERE id=release_id_value FOR UPDATE;
 IF release_status IS DISTINCT FROM 'draft' THEN RAISE EXCEPTION 'Published/retired physical content immutable'; END IF;
 IF TG_OP='DELETE' THEN RETURN OLD; ELSE RETURN NEW; END IF;
END $$;
CREATE TRIGGER catalog_combat_rules_guard BEFORE INSERT OR UPDATE OR DELETE ON public.catalog_combat_rules
 FOR EACH ROW EXECUTE FUNCTION public.catalog_guard_physical_definition();
CREATE TRIGGER item_combat_timing_guard BEFORE INSERT OR UPDATE OR DELETE ON public.item_combat_timing
 FOR EACH ROW EXECUTE FUNCTION public.catalog_guard_physical_definition();
CREATE TABLE public.physical_combat_schema_review(
 migration_key text PRIMARY KEY CHECK(migration_key='09D.3C.2.physical.v1'),
 applied_at timestamptz NOT NULL DEFAULT now(), applied_by name NOT NULL DEFAULT current_user
);
INSERT INTO public.physical_combat_schema_review(migration_key) VALUES('09D.3C.2.physical.v1');
REVOKE ALL ON public.physical_combat_schema_review FROM PUBLIC,ashenfall_app,ashenfall_publisher;
REVOKE ALL ON FUNCTION public.catalog_guard_physical_definition() FROM PUBLIC,ashenfall_app,ashenfall_publisher;
REVOKE ALL ON public.catalog_combat_rules,public.item_combat_timing FROM PUBLIC,ashenfall_app,ashenfall_publisher;
GRANT SELECT ON public.catalog_combat_rules,public.item_combat_timing TO ashenfall_app;
GRANT SELECT,INSERT,UPDATE,DELETE ON public.catalog_combat_rules,public.item_combat_timing TO ashenfall_publisher;
DO $$ BEGIN
 IF EXISTS(SELECT 1 FROM (VALUES('ashenfall_app'),('ashenfall_publisher')) r(role_name)
 CROSS JOIN (VALUES('catalog_combat_rules'),('item_combat_timing')) t(table_name)
 WHERE has_table_privilege(r.role_name,'public.'||t.table_name,
 CASE WHEN r.role_name='ashenfall_app' THEN 'INSERT,UPDATE,DELETE,TRUNCATE,REFERENCES,TRIGGER,MAINTAIN' ELSE 'TRUNCATE,REFERENCES,TRIGGER,MAINTAIN' END)
 OR pg_has_role(r.role_name,(SELECT relowner FROM pg_class WHERE oid=('public.'||t.table_name)::regclass),'USAGE')
 OR NOT has_table_privilege(r.role_name,'public.'||t.table_name,'SELECT'))
 OR EXISTS(SELECT 1 FROM (VALUES('ashenfall_app'),('ashenfall_publisher')) r(role_name)
 WHERE has_table_privilege(r.role_name,'public.physical_combat_schema_review','SELECT,INSERT,UPDATE,DELETE,TRUNCATE,REFERENCES,TRIGGER,MAINTAIN')
 OR has_function_privilege(r.role_name,'public.catalog_guard_physical_definition()','EXECUTE'))
 OR EXISTS(SELECT 1 FROM pg_class c CROSS JOIN LATERAL aclexplode(coalesce(c.relacl,acldefault('r',c.relowner))) a
 WHERE c.oid IN ('public.catalog_combat_rules'::regclass,'public.item_combat_timing'::regclass,'public.physical_combat_schema_review'::regclass) AND a.grantee=0)
 OR EXISTS(SELECT 1 FROM pg_proc p CROSS JOIN LATERAL aclexplode(coalesce(p.proacl,acldefault('f',p.proowner))) a
 WHERE p.oid='public.catalog_guard_physical_definition()'::regprocedure AND a.grantee=0)
 OR EXISTS(SELECT 1 FROM (VALUES('catalog_combat_rules'),('item_combat_timing')) t(table_name)
 CROSS JOIN (VALUES('INSERT'),('UPDATE'),('DELETE')) v(privilege_name)
 WHERE NOT has_table_privilege('ashenfall_publisher','public.'||t.table_name,v.privilege_name))
 THEN RAISE EXCEPTION 'Unexpected effective physical catalog privileges; no global-role repair authorized'; END IF;
END $$;
COMMIT;
