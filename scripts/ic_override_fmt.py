"""User-folder H6 authoring extension of the IC formatter; never writes built-ins."""

from __future__ import annotations

from pathlib import Path
import re

try:
    from . import ic_files
    from .check_ic_files import fallback_schema_check
except ImportError:
    import ic_files
    from check_ic_files import fallback_schema_check


def builtin_units(root: Path, config_path: Path):
    """Consume fmt's verified lock and reuse its H3 wire format, without another hasher."""
    if ic_files.format_tree(root, config_path, check=True) != 0:
        raise ic_files.FormatError(root, 1, "built-in fmt/lock drift; repair the build input separately")
    config = ic_files.read_json(config_path)
    lock_path = root / "ic-files.lock.yaml"
    lock_bytes = lock_path.read_bytes()
    rows = ic_files.YamlDocument(lock_path, lock_bytes).root.plain()
    sources = {}
    hashes = {}
    for row in rows:
        relative = row["path"]
        folder = relative.split("/")[0]
        matches = [(kind, policy) for kind, policy in config["kinds"].items() if policy["folder"] == folder]
        if len(matches) != 1:
            raise ic_files.FormatError(relative, 1, "built-in lock contains a non-source entry")
        kind, policy = matches[0]
        path = root / relative
        document = ic_files.YamlDocument(relative, path.read_bytes())
        # The existing formatter owns canonical H1 and H3. Reuse its lock only
        # while its exact canonical source bytes still match that lock.
        if document.render() != document.raw or ic_files.hashlib.sha256(document.raw).hexdigest() != row["sha256"]:
            raise ic_files.FormatError(relative, 1, "built-in changed after fmt check")
        sources[relative] = ic_files.Source(path, relative, kind, policy, document, set(row["uses"]))
        hashes[relative] = row["sha256"]
    identities = ic_files.source_index(list(sources.values()), config["localIdFields"])
    units = {
        identity: ic_files.ic_unit_sha256(source.relative, sources, hashes, config["loaderSemanticVersion"])
        for (kind, identity), source in identities.items()
        if kind == "ic"
    }
    return units, sources, lock_path, lock_bytes


def validate_document(document, schema, source: str):
    try:
        fallback_schema_check(document.root.plain(), schema)
    except (ValueError, TypeError, KeyError) as error:
        raise ic_files.FormatError(source, 1, f"invalid override: {error}") from error
    plain = document.root.plain()
    if type(plain.get("schema-version")) is not int or plain["schema-version"] != 1:
        raise ic_files.FormatError(source, 1, "unsupported override schema-version; explicit adjacent migration required")
    bases = [entry["ic"] for entry in plain["base"]]
    if len(set(bases)) != len(bases) or set(bases) != {entry["ic"] for entry in plain["entries"]}:
        raise ic_files.FormatError(source, 1, "override bases must uniquely match targeted ICs")
    targets = set()
    for entry in plain["entries"]:
        if not entry["reason"].strip():
            raise ic_files.FormatError(source, 1, "each override requires a nonblank reason")
        selectors = [(kind, entry[kind]) for kind in ("region", "field", "setting") if kind in entry]
        if len(selectors) > 1:
            raise ic_files.FormatError(source, 1, "an entry must select only one target kind")
        ids = [entry["ic"], entry["layout"], *(value for _, value in selectors)]
        if any(re.search(r"[*?\[\]/]", identity) for identity in ids):
            raise ic_files.FormatError(source, 1, "wildcards and path targets are forbidden")
        key = (entry["ic"], entry["layout"], tuple(selectors), entry["property"])
        if key in targets:
            raise ic_files.FormatError(source, 1, "duplicate override target")
        targets.add(key)
    return targets


def format_user_overrides(
    root: Path, builtin_root: Path, config_path: Path, check: bool, confirm_base_changes: bool
) -> int:
    root, builtin_root = root.resolve(), builtin_root.resolve()
    if not root.is_dir() or not builtin_root.is_dir():
        raise ic_files.FormatError(root, 1, "user and built-in roots must already exist")
    if root.is_relative_to(builtin_root) or builtin_root.is_relative_to(root):
        raise ic_files.FormatError(root, 1, "user and built-in roots must be separate non-nested folders")
    hashes, sources, lock_path, lock_bytes = builtin_units(builtin_root, config_path)
    schemas = ic_files.Schemas(builtin_root / "schema")
    schema_path = builtin_root / "schema/override.schema.json"
    schema = schemas.load(schema_path)
    folder = root / "overrides"
    if folder.is_symlink() or not folder.resolve().is_relative_to(root):
        raise ic_files.FormatError(folder, 1, "override folder escapes user root")
    changes = {}
    targets = set()
    for path in sorted([*folder.rglob("*.yaml"), *folder.rglob("*.yml")]):
        if path.is_symlink() or not path.resolve().is_relative_to(root):
            raise ic_files.FormatError(path.name, 1, "override symlinks / escaping paths are forbidden")
        relative = path.relative_to(root).as_posix()
        document = ic_files.YamlDocument(relative, path.read_bytes())
        plain = document.root.plain()
        if not isinstance(plain, dict) or type(plain.get("schema-version")) is not int or plain["schema-version"] != 1:
            raise ic_files.FormatError(relative, 1, "unsupported override schema-version; explicit adjacent migration required")
        base = document.root.value.get("base")
        if base is None or not isinstance(base.value, list):
            raise ic_files.FormatError(relative, 1, "override must declare a base list")
        for entry in base.value:
            if not isinstance(entry.value, dict) or "ic" not in entry.value:
                raise ic_files.FormatError(relative, entry.line, "override base must name an IC")
            identity = entry.value["ic"].value
            if not isinstance(identity, str) or identity not in hashes:
                raise ic_files.FormatError(relative, entry.line, "unknown built-in IC id")
            old = entry.value.get("sha256")
            if old is not None and not isinstance(old.value, str):
                raise ic_files.FormatError(relative, entry.line, "base sha256 must be a string")
            if old is not None and old.value not in ("", hashes[identity]) and not confirm_base_changes:
                if check:
                    print(f"{relative}: base changed; explicit --confirm-base-changes required")
                    return 1
                raise ic_files.FormatError(relative, entry.line, "base changed; explicit --confirm-base-changes required")
            entry.value["sha256"] = ic_files.Node(hashes[identity], entry.line)
        current_targets = validate_document(document, schema, relative)
        if targets & current_targets:
            raise ic_files.FormatError(relative, 1, "duplicate override target across files")
        targets.update(current_targets)
        schemas.order(document.root, schema, schema_path, relative)
        rendered = document.render()
        if rendered != document.raw:
            changes[path] = document.raw, rendered
    if lock_path.read_bytes() != lock_bytes or any(source.path.read_bytes() != source.document.raw for source in sources.values()):
        raise ic_files.FormatError(builtin_root, 1, "built-in changed during formatting; retry with stable inputs")
    for path in changes:
        print(f"{path.relative_to(root).as_posix()}: layout or generated base stamp changed")
    if check:
        return 1 if changes else 0
    ic_files.replace_all(changes)
    print(f"Formatted user overrides; changed {len(changes)} files.")
    return 0
