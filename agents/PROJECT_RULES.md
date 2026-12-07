# Ashenfall project rules

- Work incrementally within the requested milestone. Read the current project and docs/MILESTONE_01.md before changes.
- Keep Godot 4.7.2 .NET / Godot.NET.Sdk 4.7.2 and .NET 8 compatibility. Preserve Forward+ unless a change is explicitly required. Do not install dependencies or modify global system configuration.
- Keep main world composition in scenes/world, reusable environment scenes in scenes/environment, and their C# logic in scripts/world and scripts/environment. Use resources for native reusable configuration and assets for future source assets.
- Keep generation deterministic with a local configurable seed and exported counts/settings. Separate camera, environment, and future actors; avoid singleton coupling and unnecessary frameworks.
- Use C# for game logic, native .tscn/.tres for scenes/resources. The GDScript screenshot utility is validation tooling only.
- Keep the camera fixed, orthographic, and isometric with configurable inclination, azimuth, distance, and framing.
- Do not add characters, combat, inventory, networking, or backend features without a subsequent scoped request. Two-player support is future scope, not currently implemented.
- Inspect git status before editing and preserve unrelated changes. If the directory is not a repository, report it; do not initialize one without instruction.
- Preserve existing files and unrelated committed/uncommitted work. All Git mutations are exclusively under owner control: no staging, unstaging, commits, pushes, merges, rebases, resets, stashes, cleaning or branch switching. Read-only status/diff inspection is permitted. Keep task changes inside the project directory.
- Run dotnet build after code changes. Use available Godot executables to import headlessly and validate startup, with bounded execution. Document failures and unperformed checks honestly.
- Claim visual verification only after rendering and inspecting an image. On this machine, Vulkan Forward+ works; the existing Direct3D 12 setting triggers automatic fallback on the GTX 650.
- Update milestone documentation with architecture, changed files, exact launch steps, validation, and limitations.

## Visual Replaceability and Artistic Debt

- Prioritize a functional single-player RPG adventure before a major artistic overhaul. Current procedural models, animations, materials and environments are accepted as replaceable prototype assets and tracked artistic debt, not final production art. No major graphical overhaul is authorized at this stage. Accept artistic debt while avoiding new architectural debt; isolate and document existing prototype coupling rather than making gameplay depend on it.
- Keep gameplay logic independent of visual presentation. Character and enemy representations must remain replaceable without redesigning RPG domain rules, persistence, inventory identities or effective-stat contracts. Gameplay must not depend directly on specific meshes, materials, skeleton hierarchies or procedural model classes.
- Keep attack cadence, impact validation, damage and mitigation owned by gameplay rules. Synchronize animation explicitly to accepted gameplay timing through presentation adapters; replacing a clip must not silently change damage, range, impact time or recovery. Animation playback must not become the authority for hit application.
- Support future modular weapon and armor visuals through replaceable presentation bindings and attachment metadata. Equipment ownership, slots, modifiers and combat profiles must not require a particular mesh, bone name or embedded weapon model. Presentation keys may identify assets; they must not define RPG identity or gameplay eligibility.
- Keep collision, targeting volumes and navigation independent of rendering geometry wherever practical, using stable actor/collision proxies. An art replacement must not silently alter collision clearance, melee reach or traversability.
- Permit future Blender-authored glTF/GLB assets through presentation/import adapters and scene composition, without redesigning the RPG domain or persistence layer. Asset-specific mesh, material, skeleton and animation mappings belong at that presentation boundary.
- Report architectural coupling that could compromise visual replacement, with concrete source references and migration risks. Existing prototype coupling is documented debt, not a precedent for new coupling. Reduce it only when the affected boundary is changed within an explicitly approved scope; these rules do not authorize an immediate gameplay refactor or art replacement.

## Character and Weapon Animation Acceptance

- Author natural joint-driven key poses against the actual rig and calibrated weapon attachment. Inspect bind orientations, grip, wrist and elbow articulation; do not force unnatural joints to satisfy a sword-tip or hand trajectory.
- Obtain owner visual acceptance of the static poses before authoring the full animation transitions.
- Author smooth joint transitions, synchronized to the existing authoritative attack duration and impact contract. Animation never owns damage, cadence, range or hit application.
- Validate the complete motion in a development-only offline animated preview, including gameplay and diagnostic camera views and relevant equipment combinations. Obtain owner animated-preview acceptance before runtime integration.
- Integrate the approved poses, interpolation and rig binding as shared implementation wherever practical. Do not independently recreate or artistically reinterpret the approved animation during integration. Preserve accepted locomotion, other weapons and safe equipment transitions.
- Perform final gameplay acceptance after integration. Automated geometry, continuity, timing and equivalence checks complement visual acceptance; they cannot establish anatomical or artistic quality on their own.
- Retain offline preview tools as development-only authoring utilities without API/database requirements or production UI. See [animation authoring architecture](../docs/architecture/CHARACTER_ANIMATION_AUTHORING.md).

## Approved Scope and Local Operations

- Implement, integrate, diagnose and validate autonomously within the explicitly approved milestone scope. Do not request repeated approval for routine implementation choices or ordinary operations already authorized against the isolated local `ashenfall_09b3_test` database. A new milestone or an operation outside the current authorization still requires owner approval.
- Before authorized database changes, verify the actual target database, local server/cluster identity and required role/guards; apply backup and quiescence safeguards appropriate to the operation. Protect existing owner characters, inventory and histories, private backups, credentials and authentication. Never redirect test tooling to `ashenfall_dev` or weaken authentication, authorization or integrity checks. Documentation-only tasks authorize no database operations.
- Resolve ordinary technical failures and continue with safe authorized work. Stop for a demonstrated execution-policy block, missing required credential, unexpected destructive scope or material architectural decision; report the exact operation and evidence, preserve state, and request only the assistance or decision actually needed. Never bypass execution restrictions or expose secrets.
