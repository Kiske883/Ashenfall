-- REVIEW ONLY. Additive 09D.4 schema. NOT AUTHORIZED FOR EXECUTION by the implementation task.
-- No startup migration, policy seed, catalog publication, role creation or historical data rewrite.
\set ON_ERROR_STOP on
BEGIN;
SET LOCAL lock_timeout='8s';
SET LOCAL statement_timeout='30s';
SET LOCAL search_path=pg_catalog,public;
DO $$ BEGIN
 IF current_database()<>'ashenfall_09b3_test' OR current_user<>'postgres' OR session_user<>'postgres'
 OR inet_server_addr() NOT IN ('127.0.0.1'::inet,'::1'::inet) OR inet_server_addr() IS NULL OR inet_server_port() IS DISTINCT FROM 5432
 OR current_setting('server_version_num')::integer NOT BETWEEN 180000 AND 189999
 OR (SELECT system_identifier::text FROM pg_control_system())<>'7708337984335018212'
 THEN RAISE EXCEPTION 'advanced equipment target mismatch'; END IF;
END; $$;
-- Identity only above. All mutable prerequisites below are protected from publication/DML/DDL.
SELECT pg_advisory_xact_lock(1095977030,1128354865);
LOCK TABLE public."__EFMigrationsHistory",public.accounts,public.catalog_class_successors,
 public.catalog_combat_rules,public.catalog_item_successors,public.catalog_releases,public.catalog_v2_manifest,
 public.character_classes,public.character_equipment,public.class_level_rules,public.enemy_definitions,
 public.equipment_operation_receipts,public.item_combat_timing,public.item_definitions,public.item_stat_modifiers,
 public.owned_items,public.physical_combat_schema_review,public.player_characters IN ACCESS EXCLUSIVE MODE;
DO $$ BEGIN
 IF (SELECT count(*) FROM public."__EFMigrationsHistory")<>2
 OR NOT EXISTS(SELECT 1 FROM public."__EFMigrationsHistory" WHERE "MigrationId"='20261115111756_InitialRpgCatalog')
 OR NOT EXISTS(SELECT 1 FROM public."__EFMigrationsHistory" WHERE "MigrationId"='20261128000100_EquipmentOperationReceipts')
 OR EXISTS(SELECT 1 FROM public."__EFMigrationsHistory" WHERE "MigrationId"='20261206000100_AdvancedEquipmentAndLoot')
 THEN RAISE EXCEPTION 'exact migration prerequisites differ'; END IF;
 IF to_regclass('public.advanced_gameplay_policies') IS NOT NULL OR to_regclass('public.physical_combat_schema_review') IS NULL
 OR to_regclass('public.equipment_operation_receipts') IS NULL OR to_regclass('public.catalog_item_successors') IS NULL
 THEN RAISE EXCEPTION 'advanced equipment schema prerequisites differ'; END IF;
 IF (SELECT count(*) FROM public.physical_combat_schema_review WHERE migration_key='09D.3C.2.physical.v1')<>1
 OR (SELECT count(*) FROM public.catalog_releases WHERE status='published')<>1
 OR NOT EXISTS(SELECT 1 FROM public.catalog_releases r JOIN public.catalog_v2_manifest m ON m.release_id=r.id
 WHERE r.id='8bd7d3a0-1ecd-4910-912f-60a8d01f3f4c' AND r.version_key='reviewed-initial-physical-v3' AND r.status='published'
 AND m.hash_format='ASHENFALL-CATALOG-CONTENT-V3' AND m.content_sha256='48ce3a81a85cb1c179e8287510e30f33a68c9e500cc49d27aac01116af24786a')
 THEN RAISE EXCEPTION 'reviewed baseline differs; stop without rewriting it'; END IF;
 PERFORM pg_stat_clear_snapshot();
 IF EXISTS(SELECT 1 FROM pg_stat_activity WHERE datname=current_database() AND pid<>pg_backend_pid()) THEN RAISE EXCEPTION 'quiescence required'; END IF;
 IF EXISTS(SELECT 1 FROM (VALUES
 ('catalog_release_guard','catalog_releases','catalog_guard_release',31),
 ('character_class_catalog_guard','character_classes','catalog_guard_definition',31),
 ('enemy_definition_catalog_guard','enemy_definitions','catalog_guard_definition',31),
 ('item_definition_catalog_guard','item_definitions','catalog_guard_definition',31),
 ('class_level_rule_catalog_guard','class_level_rules','catalog_guard_derived_definition',31),
 ('item_modifier_catalog_guard','item_stat_modifiers','catalog_guard_derived_definition',31),
 ('character_mutation_guard','player_characters','character_guard_mutation',23),
 ('owned_item_mutation_guard','owned_items','owned_item_guard_mutation',31),
 ('equipment_mutation_guard','character_equipment','equipment_guard_mutation',23),
 ('catalog_v2_manifest_guard','catalog_v2_manifest','catalog_guard_v2_manifest',31),
 ('catalog_class_successor_guard','catalog_class_successors','catalog_guard_class_successor',31),
 ('catalog_item_successor_guard','catalog_item_successors','catalog_guard_item_successor',31),
 ('catalog_combat_rules_guard','catalog_combat_rules','catalog_guard_physical_definition',31),
 ('item_combat_timing_guard','item_combat_timing','catalog_guard_physical_definition',31)) expected(trigger_name,relation_name,function_name,event_type)
 WHERE NOT EXISTS(SELECT 1 FROM pg_trigger t JOIN pg_class c ON c.oid=t.tgrelid
 JOIN pg_namespace n ON n.oid=c.relnamespace JOIN pg_proc f ON f.oid=t.tgfoid
 JOIN pg_namespace fn ON fn.oid=f.pronamespace
 WHERE NOT t.tgisinternal AND t.tgconstraint=0 AND t.tgenabled='O' AND t.tgtype=expected.event_type
 AND t.tgqual IS NULL AND t.tgnargs=0 AND NOT t.tgdeferrable AND NOT t.tginitdeferred
 AND n.nspname='public' AND c.relname=expected.relation_name AND t.tgname=expected.trigger_name
 AND fn.nspname='public' AND f.proname=expected.function_name AND f.pronargs=0
 AND f.prorettype='trigger'::regtype AND NOT f.prosecdef)) THEN RAISE EXCEPTION 'existing trigger identity differs'; END IF;
 IF NOT EXISTS(SELECT 1 FROM pg_index i WHERE i.indexrelid='public.catalog_one_published'::regclass
 AND i.indrelid='public.catalog_releases'::regclass AND i.indisunique AND i.indisvalid AND i.indisready
 AND i.indnkeyatts=1 AND i.indnatts=1 AND i.indkey[0]=(SELECT attnum FROM pg_attribute WHERE attrelid=i.indrelid AND attname='status')
 AND pg_get_expr(i.indpred,i.indrelid)='(status = ''published''::text)') THEN RAISE EXCEPTION 'published release index identity differs'; END IF;
 IF NOT EXISTS(SELECT 1 FROM pg_roles WHERE rolname='ashenfall_app' AND NOT rolsuper AND NOT rolcreatedb AND NOT rolcreaterole AND NOT rolbypassrls AND NOT rolreplication)
 OR EXISTS(SELECT 1 FROM pg_auth_members WHERE member=(SELECT oid FROM pg_roles WHERE rolname='ashenfall_app'))
 OR has_schema_privilege('ashenfall_app','public','CREATE') THEN RAISE EXCEPTION 'runtime privileges differ'; END IF;
END; $$;
CREATE TABLE public.advanced_gameplay_policies (
 id uuid PRIMARY KEY CHECK(id<>'00000000-0000-0000-0000-000000000000'),
 version_key varchar(64) NOT NULL UNIQUE,
 content_sha256 varchar(64) NOT NULL CHECK(content_sha256 ~ '^[0-9a-f]{64}$'),
 snapshot_json jsonb NOT NULL CHECK((jsonb_typeof(snapshot_json)='object' AND snapshot_json ?& ARRAY['schemaVersion','version','catalogHash','mapKey','mapRevision','bounds','pickupRadius','verticalTolerance','spawns','rewards','generators'] AND snapshot_json->>'schemaVersion'='1' AND snapshot_json->>'version'=version_key AND octet_length(snapshot_json::text)<=524288) IS TRUE),
 published boolean NOT NULL DEFAULT false
);
CREATE TABLE public.advanced_item_instances (
 item_id uuid PRIMARY KEY,
 character_id uuid NOT NULL REFERENCES public.player_characters(id) ON DELETE RESTRICT,
 snapshot_json jsonb NOT NULL CHECK((jsonb_typeof(snapshot_json)='object' AND snapshot_json ?& ARRAY['schemaVersion','ownedItemId','generated','experience','customName','revision'] AND snapshot_json->>'schemaVersion'='1' AND snapshot_json->>'ownedItemId'=item_id::text AND jsonb_typeof(snapshot_json->'experience')='number' AND jsonb_typeof(snapshot_json->'revision')='number' AND (snapshot_json->>'experience')::bigint>=0 AND (snapshot_json->>'revision')::bigint>=1 AND octet_length(snapshot_json::text)<=65536) IS TRUE),
 generation_sha256 varchar(64) CHECK(generation_sha256 ~ '^[0-9a-f]{64}$'),
 CHECK((snapshot_json->'generated'='null'::jsonb)=(generation_sha256 IS NULL)),
 FOREIGN KEY(item_id,character_id) REFERENCES public.owned_items(id,character_id) ON DELETE CASCADE,
 UNIQUE(item_id,character_id)
);
CREATE TABLE public.advanced_item_sockets (
 item_id uuid NOT NULL,
 character_id uuid NOT NULL,
 socket_index integer NOT NULL CHECK(socket_index BETWEEN 0 AND 7),
 gem_id uuid NOT NULL UNIQUE,
 PRIMARY KEY(item_id,socket_index),CHECK(gem_id<>item_id),
 FOREIGN KEY(item_id,character_id) REFERENCES public.advanced_item_instances(item_id,character_id) ON DELETE RESTRICT,
 FOREIGN KEY(gem_id,character_id) REFERENCES public.advanced_item_instances(item_id,character_id) ON DELETE RESTRICT
);
CREATE TABLE public.advanced_encounter_runs (
 id uuid PRIMARY KEY,
 character_id uuid NOT NULL REFERENCES public.player_characters(id) ON DELETE RESTRICT,
 policy_id uuid NOT NULL REFERENCES public.advanced_gameplay_policies(id) ON DELETE RESTRICT,
 is_current boolean NOT NULL,
 snapshot_json jsonb NOT NULL CHECK((snapshot_json ?& ARRAY['id','policyHash','current','spawns'] AND jsonb_typeof(snapshot_json->'current')='boolean' AND snapshot_json->>'id'=id::text AND (snapshot_json->>'current')::boolean=is_current AND jsonb_typeof(snapshot_json->'spawns')='array' AND jsonb_array_length(snapshot_json->'spawns') BETWEEN 1 AND 32 AND octet_length(snapshot_json::text)<=65536) IS TRUE),
 UNIQUE(id,character_id)
);
CREATE UNIQUE INDEX advanced_one_current_run ON public.advanced_encounter_runs(character_id) WHERE is_current;
CREATE TABLE public.advanced_ground_drops (
 id uuid PRIMARY KEY,
 character_id uuid NOT NULL,
 run_id uuid NOT NULL,
 spawn_key varchar(64) NOT NULL,
 claimed boolean NOT NULL DEFAULT false,
 generation_sha256 varchar(64) NOT NULL CHECK(generation_sha256 ~ '^[0-9a-f]{64}$'),
 snapshot_json jsonb NOT NULL CHECK((snapshot_json ?& ARRAY['id','runId','spawnKey','position','item','claimed'] AND jsonb_typeof(snapshot_json->'claimed')='boolean' AND jsonb_typeof(snapshot_json->'item')='object' AND jsonb_typeof(snapshot_json->'position')='object' AND snapshot_json->>'id'=id::text AND snapshot_json->>'runId'=run_id::text AND snapshot_json->>'spawnKey'=spawn_key AND (snapshot_json->>'claimed')::boolean=claimed AND octet_length(snapshot_json::text)<=65536) IS TRUE),
 FOREIGN KEY(run_id,character_id) REFERENCES public.advanced_encounter_runs(id,character_id) ON DELETE RESTRICT,
 UNIQUE(run_id,spawn_key),UNIQUE(id,character_id)
);
ALTER TABLE public.advanced_ground_drops ADD CONSTRAINT advanced_generation_uuid CHECK(
 (jsonb_typeof(snapshot_json#>'{item,generationId}')='string' AND
 (snapshot_json#>>'{item,generationId}')::uuid IS NOT NULL AND
 (snapshot_json#>>'{item,generationId}')::uuid<>'00000000-0000-0000-0000-000000000000'::uuid) IS TRUE);
CREATE UNIQUE INDEX advanced_generated_identity ON public.advanced_ground_drops(((snapshot_json#>>'{item,generationId}')::uuid));
CREATE INDEX advanced_unclaimed_drops ON public.advanced_ground_drops(character_id,run_id) WHERE NOT claimed;
CREATE INDEX advanced_instances_by_character ON public.advanced_item_instances(character_id);
CREATE TABLE public.advanced_operation_receipts (
 character_id uuid NOT NULL REFERENCES public.player_characters(id) ON DELETE RESTRICT,
 operation_id uuid NOT NULL CHECK(operation_id<>'00000000-0000-0000-0000-000000000000'),
 request_sha256 varchar(64) NOT NULL CHECK(request_sha256 ~ '^[0-9a-f]{64}$'),
 outcome_json jsonb NOT NULL CHECK((jsonb_typeof(outcome_json)='object' AND outcome_json ?& ARRAY['schemaVersion','characterId','operationId','requestHash','kind','revision','runId','itemId','characterExperienceAwarded','equipmentExperienceRecipients','message','itemAwards'] AND outcome_json->>'schemaVersion'='1' AND outcome_json->>'characterId'=character_id::text AND outcome_json->>'operationId'=operation_id::text AND outcome_json->>'requestHash'=request_sha256 AND octet_length(outcome_json::text)<=65536) IS TRUE),
 PRIMARY KEY(character_id,operation_id)
);
CREATE FUNCTION public.advanced_lifecycle_guard() RETURNS trigger LANGUAGE plpgsql SET search_path=pg_catalog,public AS $$
BEGIN
 IF TG_TABLE_NAME='advanced_gameplay_policies' THEN
  IF TG_OP='DELETE' THEN RAISE EXCEPTION 'retain policy provenance'; END IF;
  IF TG_OP='INSERT' AND NEW.published THEN RAISE EXCEPTION 'policy starts as draft'; END IF;
  IF TG_OP='UPDATE' AND OLD.published AND NEW IS DISTINCT FROM OLD THEN RAISE EXCEPTION 'immutable published policy'; END IF;
  RETURN NEW;
 END IF;
 IF TG_OP='DELETE' THEN RAISE EXCEPTION 'retain encounter history'; END IF;
 IF TG_TABLE_NAME='advanced_encounter_runs' THEN
  IF NOT EXISTS(SELECT 1 FROM public.advanced_gameplay_policies p WHERE p.id=NEW.policy_id AND p.published AND p.content_sha256=NEW.snapshot_json->>'policyHash') THEN RAISE EXCEPTION 'published policy and matching run hash required'; END IF;
 ELSE
  IF TG_OP='INSERT' AND NEW.claimed THEN RAISE EXCEPTION 'drop must begin unclaimed'; END IF;
 END IF;
 PERFORM 1 FROM public.player_characters WHERE id=NEW.character_id AND deleted_at IS NULL FOR UPDATE;
 IF NOT FOUND THEN RAISE EXCEPTION 'active owner required'; END IF;
 IF TG_OP='UPDATE' THEN
  IF NEW.id<>OLD.id OR NEW.character_id<>OLD.character_id THEN RAISE EXCEPTION 'immutable identity'; END IF;
  IF TG_TABLE_NAME='advanced_ground_drops' THEN
   IF NEW.run_id<>OLD.run_id OR NEW.spawn_key<>OLD.spawn_key OR NEW.generation_sha256<>OLD.generation_sha256
   OR (OLD.claimed AND NOT NEW.claimed) OR (NEW.snapshot_json-'claimed') IS DISTINCT FROM (OLD.snapshot_json-'claimed') THEN RAISE EXCEPTION 'immutable generated drop'; END IF;
  ELSE
   IF NEW.policy_id<>OLD.policy_id OR (NOT OLD.is_current AND NEW.is_current)
   OR (NEW.snapshot_json-'spawns'-'current') IS DISTINCT FROM (OLD.snapshot_json-'spawns'-'current') THEN RAISE EXCEPTION 'immutable run provenance'; END IF;
   IF jsonb_array_length(OLD.snapshot_json->'spawns')<>jsonb_array_length(NEW.snapshot_json->'spawns') OR EXISTS(SELECT 1 FROM jsonb_array_elements(OLD.snapshot_json->'spawns') o WHERE NOT EXISTS(SELECT 1 FROM jsonb_array_elements(NEW.snapshot_json->'spawns') n WHERE n->>'key'=o->>'key' AND (n-'defeated'-'experienceRecipients'-'itemAwards'-'lootResult'-'dropId'-'dropRoll')=(o-'defeated'-'experienceRecipients'-'itemAwards'-'lootResult'-'dropId'-'dropRoll') AND (NOT (o->>'defeated')::boolean OR n=o))) THEN RAISE EXCEPTION 'invalid defeat transition'; END IF;
  END IF;
 END IF;
 RETURN NEW;
END; $$;
CREATE TRIGGER advanced_policy_guard BEFORE INSERT OR UPDATE OR DELETE ON public.advanced_gameplay_policies FOR EACH ROW EXECUTE FUNCTION public.advanced_lifecycle_guard();
CREATE TRIGGER advanced_run_guard BEFORE INSERT OR UPDATE OR DELETE ON public.advanced_encounter_runs FOR EACH ROW EXECUTE FUNCTION public.advanced_lifecycle_guard();
CREATE TRIGGER advanced_drop_guard BEFORE INSERT OR UPDATE OR DELETE ON public.advanced_ground_drops FOR EACH ROW EXECUTE FUNCTION public.advanced_lifecycle_guard();
-- All writers use character lock -> owned rows -> instance/socket rows.
CREATE FUNCTION public.advanced_instance_guard() RETURNS trigger LANGUAGE plpgsql SET search_path=pg_catalog,public AS $$
DECLARE owner_id uuid;
BEGIN
 owner_id=CASE WHEN TG_OP='DELETE' THEN OLD.character_id ELSE NEW.character_id END;
 PERFORM 1 FROM public.player_characters WHERE id=owner_id AND deleted_at IS NULL FOR UPDATE;
 IF NOT FOUND THEN RAISE EXCEPTION 'active instance owner required'; END IF;
 IF TG_OP='DELETE' THEN
  IF EXISTS(SELECT 1 FROM public.owned_items WHERE id=OLD.item_id) THEN RAISE EXCEPTION 'remove instance only through owned item lifecycle'; END IF;
  RETURN OLD;
 END IF;
 IF NOT EXISTS(SELECT 1 FROM public.owned_items WHERE id=NEW.item_id AND character_id=NEW.character_id AND quantity=1) THEN RAISE EXCEPTION 'quantity-one owned instance required'; END IF;
 IF TG_OP='UPDATE' AND (NEW.item_id<>OLD.item_id OR NEW.character_id<>OLD.character_id OR NEW.generation_sha256 IS DISTINCT FROM OLD.generation_sha256 OR NEW.snapshot_json->'generated' IS DISTINCT FROM OLD.snapshot_json->'generated' OR (NEW.snapshot_json->>'experience')::bigint<(OLD.snapshot_json->>'experience')::bigint) THEN RAISE EXCEPTION 'immutable generation or decreasing XP'; END IF;
 IF TG_OP='UPDATE' AND NEW.snapshot_json IS DISTINCT FROM OLD.snapshot_json
 AND (NEW.snapshot_json->>'revision')::bigint<>(OLD.snapshot_json->>'revision')::bigint+1 THEN RAISE EXCEPTION 'instance changes require next owned revision'; END IF;
 RETURN NEW;
END; $$;
CREATE TRIGGER advanced_instance_guard BEFORE INSERT OR UPDATE OR DELETE ON public.advanced_item_instances FOR EACH ROW EXECUTE FUNCTION public.advanced_instance_guard();
CREATE FUNCTION public.advanced_owned_guard() RETURNS trigger LANGUAGE plpgsql SET search_path=pg_catalog,public AS $$
DECLARE owned_id uuid;owner_id uuid;
BEGIN
 owned_id=CASE WHEN TG_OP='DELETE' THEN OLD.id ELSE NEW.id END;
 owner_id=CASE WHEN TG_OP='DELETE' THEN OLD.character_id ELSE NEW.character_id END;
 PERFORM 1 FROM public.player_characters WHERE id=owner_id FOR UPDATE;
 IF TG_OP='DELETE' THEN
  IF EXISTS(SELECT 1 FROM public.advanced_item_sockets WHERE item_id=owned_id OR gem_id=owned_id) THEN RAISE EXCEPTION 'extract gems before removing host or gem'; END IF;
  RETURN OLD;
 END IF;
 IF NEW.quantity<>1 AND EXISTS(SELECT 1 FROM public.advanced_item_instances WHERE item_id=owned_id) THEN RAISE EXCEPTION 'individual instance must have quantity one'; END IF;
 RETURN NEW;
END; $$;
CREATE TRIGGER advanced_owned_guard BEFORE INSERT OR UPDATE OR DELETE ON public.owned_items FOR EACH ROW EXECUTE FUNCTION public.advanced_owned_guard();
CREATE FUNCTION public.advanced_instance_consistency() RETURNS trigger LANGUAGE plpgsql SET search_path=pg_catalog,public AS $$
DECLARE s jsonb;generation_hash text;owned_id uuid;owner_id uuid;
BEGIN
 IF TG_TABLE_NAME='owned_items' THEN owned_id=NEW.id; ELSE owned_id=NEW.item_id; END IF;
 SELECT snapshot_json,generation_sha256,character_id INTO s,generation_hash,owner_id FROM public.advanced_item_instances WHERE item_id=owned_id;
 IF NOT FOUND THEN RETURN NULL; END IF; -- Legitimate owned deletion cascades metadata; history is retained.
 IF NOT EXISTS(SELECT 1 FROM public.owned_items WHERE id=owned_id AND character_id=owner_id AND quantity=1 AND row_revision=(s->>'revision')::bigint) THEN RAISE EXCEPTION 'instance/item revision or quantity mismatch'; END IF;
 IF s->'generated'<>'null'::jsonb AND NOT EXISTS(SELECT 1 FROM public.advanced_ground_drops d WHERE d.claimed AND d.character_id=owner_id AND d.generation_sha256=generation_hash AND d.snapshot_json->'item'=s->'generated' AND (d.snapshot_json#>>'{item,generationId}')::uuid=owned_id AND EXISTS(SELECT 1 FROM public.owned_items o JOIN public.item_definitions definition ON definition.id=o.item_definition_id
 WHERE o.id=owned_id AND o.character_id=owner_id AND NOT definition.stackable AND definition.max_stack=1
 AND definition.code=s#>>'{generated,definitionCode}' AND definition.category=s#>>'{generated,category}'
 AND definition.equip_slot IS NOT DISTINCT FROM s#>>'{generated,equipSlot}'
 AND definition.hand_requirement IS NOT DISTINCT FROM (s#>>'{generated,handRequirement}')::smallint
 AND (definition.id=(s#>>'{generated,definitionId}')::uuid OR EXISTS(SELECT 1 FROM public.catalog_item_successors m WHERE m.source_item_id=(s#>>'{generated,definitionId}')::uuid AND m.target_item_id=definition.id)))) THEN RAISE EXCEPTION 'generated instance requires claimed immutable outcome and matching hash'; END IF;
 RETURN NULL;
END; $$;
CREATE CONSTRAINT TRIGGER advanced_instance_consistency AFTER INSERT OR UPDATE ON public.advanced_item_instances DEFERRABLE INITIALLY DEFERRED FOR EACH ROW EXECUTE FUNCTION public.advanced_instance_consistency();
CREATE CONSTRAINT TRIGGER advanced_owned_consistency AFTER INSERT OR UPDATE ON public.owned_items DEFERRABLE INITIALLY DEFERRED FOR EACH ROW EXECUTE FUNCTION public.advanced_instance_consistency();
CREATE FUNCTION public.advanced_socket_guard() RETURNS trigger LANGUAGE plpgsql SET search_path=pg_catalog,public AS $$
DECLARE owner_id uuid;
BEGIN
 owner_id=CASE WHEN TG_OP='DELETE' THEN OLD.character_id ELSE NEW.character_id END;
 PERFORM 1 FROM public.player_characters WHERE id=owner_id AND deleted_at IS NULL FOR UPDATE;
 IF NOT FOUND THEN RAISE EXCEPTION 'active socket owner required'; END IF;
 IF TG_OP='UPDATE' AND NEW IS DISTINCT FROM OLD THEN RAISE EXCEPTION 'extract and insert instead of reassigning socket'; END IF;
 IF TG_OP='DELETE' THEN RETURN OLD; END IF;RETURN NEW;
END; $$;
CREATE TRIGGER advanced_socket_guard BEFORE INSERT OR UPDATE OR DELETE ON public.advanced_item_sockets FOR EACH ROW EXECUTE FUNCTION public.advanced_socket_guard();
CREATE FUNCTION public.advanced_socket_consistency() RETURNS trigger LANGUAGE plpgsql SET search_path=pg_catalog,public AS $$
DECLARE h jsonb;g jsonb;occupancy public.advanced_item_sockets%ROWTYPE;
BEGIN
 SELECT * INTO occupancy FROM public.advanced_item_sockets WHERE item_id=NEW.item_id AND socket_index=NEW.socket_index;
 IF NOT FOUND THEN RETURN NULL; END IF; -- Insert followed by extraction in this transaction is valid.
 SELECT snapshot_json->'generated' INTO h FROM public.advanced_item_instances WHERE item_id=occupancy.item_id AND character_id=occupancy.character_id;
 SELECT snapshot_json->'generated' INTO g FROM public.advanced_item_instances WHERE item_id=occupancy.gem_id AND character_id=occupancy.character_id;
 IF h->>'kind' IS DISTINCT FROM 'equipment' OR g->>'kind' IS DISTINCT FROM 'gem' OR occupancy.socket_index>=(h->>'socketCount')::integer
 OR NOT COALESCE(h->'allowedGemTags' ? (g->>'gemTag'),false) OR EXISTS(SELECT 1 FROM public.character_equipment WHERE owned_item_id=occupancy.gem_id)
 THEN RAISE EXCEPTION 'invalid socket occupancy'; END IF;
 RETURN NULL;
END; $$;
CREATE CONSTRAINT TRIGGER advanced_socket_consistency AFTER INSERT OR UPDATE ON public.advanced_item_sockets DEFERRABLE INITIALLY DEFERRED FOR EACH ROW EXECUTE FUNCTION public.advanced_socket_consistency();
CREATE FUNCTION public.advanced_claim_consistency() RETURNS trigger LANGUAGE plpgsql SET search_path=pg_catalog,public AS $$
BEGIN
 -- Only the actual false -> true transition requires ownership. Later legitimate removal preserves the claimed history.
 IF NOT OLD.claimed AND NEW.claimed AND NOT EXISTS(
 SELECT 1 FROM public.advanced_ground_drops d JOIN public.advanced_item_instances a
 ON a.item_id=(d.snapshot_json#>>'{item,generationId}')::uuid AND a.character_id=d.character_id
 JOIN public.owned_items o ON o.id=a.item_id AND o.character_id=a.character_id
 JOIN public.item_definitions definition ON definition.id=o.item_definition_id
 WHERE d.id=NEW.id AND d.claimed AND o.quantity=1 AND o.row_revision=(a.snapshot_json->>'revision')::bigint
 AND a.generation_sha256=d.generation_sha256 AND a.snapshot_json->'generated'=d.snapshot_json->'item'
 AND NOT definition.stackable AND definition.max_stack=1
 AND definition.code=d.snapshot_json#>>'{item,definitionCode}' AND definition.category=d.snapshot_json#>>'{item,category}'
 AND definition.equip_slot IS NOT DISTINCT FROM d.snapshot_json#>>'{item,equipSlot}'
 AND definition.hand_requirement IS NOT DISTINCT FROM (d.snapshot_json#>>'{item,handRequirement}')::smallint
 AND (definition.id=(d.snapshot_json#>>'{item,definitionId}')::uuid OR EXISTS(SELECT 1 FROM public.catalog_item_successors m WHERE m.source_item_id=(d.snapshot_json#>>'{item,definitionId}')::uuid AND m.target_item_id=definition.id))) THEN RAISE EXCEPTION 'claim requires exact owned instance at commit'; END IF;
 RETURN NULL;
END; $$;
CREATE CONSTRAINT TRIGGER advanced_claim_consistency AFTER UPDATE ON public.advanced_ground_drops DEFERRABLE INITIALLY DEFERRED FOR EACH ROW EXECUTE FUNCTION public.advanced_claim_consistency();
CREATE FUNCTION public.advanced_equipment_socket_guard() RETURNS trigger LANGUAGE plpgsql SET search_path=pg_catalog,public AS $$ BEGIN
 IF EXISTS(SELECT 1 FROM public.advanced_item_sockets WHERE gem_id=NEW.owned_item_id) THEN RAISE EXCEPTION 'socketed gem unavailable'; END IF;RETURN NEW;END; $$;
CREATE TRIGGER advanced_equipment_socket_guard BEFORE INSERT OR UPDATE ON public.character_equipment FOR EACH ROW EXECUTE FUNCTION public.advanced_equipment_socket_guard();
-- New publication guard extends coverage to pending generated drops. Original guards/hashes remain intact.
CREATE FUNCTION public.advanced_publication_guard() RETURNS trigger LANGUAGE plpgsql SET search_path=pg_catalog,public AS $$ BEGIN
 IF NEW.status='published' AND OLD.status IS DISTINCT FROM NEW.status AND EXISTS(
 SELECT 1 FROM public.advanced_ground_drops d WHERE NOT d.claimed AND NOT EXISTS(
 SELECT 1 FROM public.item_definitions i LEFT JOIN public.catalog_item_successors m ON m.target_item_id=i.id
 WHERE i.catalog_release_id=NEW.id AND (i.id=(d.snapshot_json#>>'{item,definitionId}')::uuid OR m.source_item_id=(d.snapshot_json#>>'{item,definitionId}')::uuid)
 AND i.code=d.snapshot_json#>>'{item,definitionCode}' AND i.category=d.snapshot_json#>>'{item,category}'
 AND i.equip_slot IS NOT DISTINCT FROM d.snapshot_json#>>'{item,equipSlot}' AND i.hand_requirement IS NOT DISTINCT FROM (d.snapshot_json#>>'{item,handRequirement}')::smallint AND NOT i.stackable AND i.max_stack=1))
 THEN RAISE EXCEPTION 'pending generated loot lacks compatible successor'; END IF;RETURN NEW;END; $$;
CREATE TRIGGER advanced_publication_guard BEFORE UPDATE ON public.catalog_releases FOR EACH ROW EXECUTE FUNCTION public.advanced_publication_guard();
REVOKE ALL ON public.advanced_gameplay_policies,public.advanced_item_instances,public.advanced_item_sockets,public.advanced_encounter_runs,public.advanced_ground_drops,public.advanced_operation_receipts FROM PUBLIC;
GRANT SELECT ON public.advanced_gameplay_policies TO ashenfall_app;
GRANT SELECT,INSERT,UPDATE ON public.advanced_item_instances,public.advanced_encounter_runs,public.advanced_ground_drops TO ashenfall_app;
GRANT SELECT,INSERT,DELETE ON public.advanced_item_sockets TO ashenfall_app;
GRANT SELECT,INSERT ON public.advanced_operation_receipts TO ashenfall_app;
REVOKE ALL ON FUNCTION public.advanced_lifecycle_guard(),public.advanced_instance_guard(),public.advanced_owned_guard(),public.advanced_instance_consistency(),public.advanced_socket_guard(),public.advanced_socket_consistency(),public.advanced_claim_consistency(),public.advanced_equipment_socket_guard(),public.advanced_publication_guard() FROM PUBLIC;
INSERT INTO public."__EFMigrationsHistory"("MigrationId","ProductVersion") VALUES('20261206000100_AdvancedEquipmentAndLoot','8.0.11');
COMMIT;
