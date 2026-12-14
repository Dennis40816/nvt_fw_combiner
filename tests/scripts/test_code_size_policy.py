"""ADR 0093 whole-source comparisons and C# type diagnostics."""

import json

import pytest

from scripts import code_size_policy as policy
from scripts.dup_ratchet import git


@pytest.fixture
def root(tmp_path, monkeypatch):
    monkeypatch.delenv("GITHUB_EVENT_NAME", raising=False)
    git(tmp_path, "init", "-q", "-b", "feature")
    return tmp_path


def commit(root):
    git(root, "-c", "user.name=test", "-c", "user.email=test@example.invalid",
        "-c", "commit.gpgsign=false", "commit", "-qm", "source")
    return git(root, "rev-parse", "HEAD").decode().strip()


def write(root, path, text):
    target = root / path
    target.parent.mkdir(parents=True, exist_ok=True)
    target.write_text(text, encoding="utf-8")
    git(root, "add", path)


def sized_type(root, lines, *, declaration="class"):
    write(root, "src/Product/Hot.cs",
          f"namespace Product;\npublic {declaration} Hot {{\n"
          + "// body\n" * (lines - 3) + "}\n")


def test_pr_compares_tracked_sources_at_merge_base_and_event_head(root, monkeypatch, capsys):
    write(root, "src/Product/Types.cs", "class A {}\n \nclass B {}\nclass C {}\n")
    write(root, "src/View.axaml", "<View>\n\t\n</View>\n")
    write(root, "tests/Outside.cs", "class TestOnly {}\n")
    write(root, "src/Product/data.json", "{}\n")
    commit(root)
    git(root, "branch", "target")
    write(root, "src/Product/Types.cs", "class A {}\nclass B {}\n")
    write(root, "src/View.axaml", "<View/>\n")
    head = commit(root)
    git(root, "switch", "-q", "target")
    write(root, "src/New.cs", "class New {}\n")
    base = commit(root)
    (root / "src/Untracked.cs").write_text("class Untracked {}\n", encoding="utf-8")
    event = root / "event.json"
    event.write_text(json.dumps({"pull_request": {"base": {"sha": base}, "head": {"sha": head}}}),
                     encoding="utf-8")
    monkeypatch.setenv("GITHUB_EVENT_NAME", "pull_request")
    monkeypatch.setenv("GITHUB_EVENT_PATH", str(event))

    assert policy.validate_code_size_policy(root) == []
    assert "Source size: base 5, head 3, net -2" in capsys.readouterr().out


def test_file_split_preserves_total(root, capsys):
    write(root, "src/One.cs", "class A {}\nclass B {}\n")
    base = commit(root)
    write(root, "src/One.cs", "class A {}\n")
    write(root, "src/Two.cs", "class B {}\n")
    commit(root)
    assert policy.validate_code_size_policy(root, base) == []
    assert "Source size: base 2, head 2, net 0" in capsys.readouterr().out


def test_deleting_a_tracked_file_lowers_total_even_if_it_remains_on_disk(root, capsys):
    write(root, "src/One.cs", "class A {}\n")
    write(root, "src/View.axaml", "<View>\n</View>\n")
    base = commit(root)
    git(root, "rm", "--cached", "src/View.axaml")
    commit(root)
    assert policy.validate_code_size_policy(root, base) == []
    assert "Source size: base 3, head 1, net -2" in capsys.readouterr().out


def test_large_partial_type_growth_is_diagnostic(root, capsys):
    sized_type(root, 1999, declaration="partial class")
    base = commit(root)
    write(root, "src/Product/Other.cs", "namespace Product;\npartial class Hot {}\n")
    commit(root)
    assert policy.validate_code_size_policy(root, base) == []
    output = capsys.readouterr().out
    assert "Source size: base 1999, head 2001, net +2" in output
    assert "Product.Hot (2001 nonblank lines)" in output


def test_missing_comparison_base_is_an_error(root):
    sized_type(root, 3)
    commit(root)
    error, = policy.validate_code_size_policy(root, "unknown-base")
    assert error.startswith("Cannot measure source size: ")
    assert "merge-base" in error


def test_pull_request_event_without_base_is_an_error(root, monkeypatch):
    sized_type(root, 3)
    head = commit(root)
    event = root / "event.json"
    event.write_text(json.dumps({"pull_request": {"head": {"sha": head}}}), encoding="utf-8")
    monkeypatch.setenv("GITHUB_EVENT_NAME", "pull_request")
    monkeypatch.setenv("GITHUB_EVENT_PATH", str(event))
    assert policy.validate_code_size_policy(root) == ["Cannot measure source size: 'base'"]


def test_gitlink_with_a_source_suffix_is_an_error(root):
    sized_type(root, 3)
    head = commit(root)
    git(root, "update-index", "--add", "--cacheinfo", f"160000,{head},src/Linked.cs")
    commit(root)
    error, = policy.validate_code_size_policy(root)
    assert error.startswith("Cannot measure source size: HEAD:src/Linked.cs is not a blob")


@pytest.mark.parametrize("declaration", ["class", "partial class", "struct", "record", "record struct", "interface", "enum"])
def test_single_file_types_are_measured(root, declaration):
    sized_type(root, 2000, declaration=declaration)
    commit(root)
    aggregate, = policy.measure_code_size(root).type_aggregates
    assert (aggregate.name, aggregate.file_count, aggregate.nonblank_lines) == ("Product.Hot", 1, 2000)


def test_split_and_two_type_files_count_whole_file_once_for_each_type(root):
    write(root, "src/Product/One.cs", "namespace Product;\npartial class A {}\npartial class A {}\nclass B {}\n\n")
    write(root, "src/Product/Two.cs", "namespace Product;\npartial class A {}\n")
    commit(root)
    snapshot = policy.measure_code_size(root)
    assert snapshot.production_nonblank == 6
    aggregates = {a.name: (a.file_count, a.nonblank_lines) for a in snapshot.type_aggregates}
    assert aggregates == {"Product.A": (2, 6), "Product.B": (1, 4)}


def test_namespace_nested_and_generic_identities_do_not_collide(root):
    write(root, "src/Product/One.cs", "namespace First { class Outer { class Item {} } class Item {} }\nnamespace Second { class Item<T> {} class Item {} }\n")
    commit(root)
    names = {a.name for a in policy.measure_code_size(root).type_aggregates}
    assert names == {"First.Outer", "First.Outer.Item", "First.Item", "Second.Item`1", "Second.Item"}


def test_comments_and_literals_do_not_declare_types(root):
    write(root, "src/Product/One.cs", 'namespace Product;\nclass Real { string x = "class Fake {}"; }\n// class Comment {}\n/* record Another {} */\n')
    commit(root)
    assert [a.name for a in policy.measure_code_size(root).type_aggregates] == ["Product.Real"]


def test_global_types_and_delegates_are_measured(root):
    write(root, "src/Product/One.cs", "class Global {}\npublic delegate void Callback(int x);\n")
    commit(root)
    assert {a.name for a in policy.measure_code_size(root).type_aggregates} == {"Global", "Callback"}


@pytest.mark.parametrize("declaration,name", [
    ("public delegate (int X, int Y) Callback();", "Product.Callback"),
    ("public delegate System.Func<(int X, int Y)> Callback();", "Product.Callback"),
    ("public delegate System.Func<(T X, T Y)> Callback<T>();", "Product.Callback`1"),
    ("public delegate ref readonly (int X, int Y) Callback();", "Product.Callback"),
    ("public delegate ref readonly (T X, T Y) Callback<T>();", "Product.Callback`1"),
    ("public delegate ref (int X, int Y) Callback();", "Product.Callback"),
    ("public delegate ref readonly int Callback();", "Product.Callback"),
])
def test_tuple_return_delegate_is_measured_by_its_declared_name(root, declaration, name):
    write(root, "src/Product/Delegate.cs", "namespace Product;\n" + declaration + "\n" + "// body\n" * 1998)
    commit(root)
    aggregate, = policy.measure_code_size(root).type_aggregates
    assert (aggregate.name, aggregate.nonblank_lines) == (name, 2000)


def test_anonymous_delegate_is_not_a_type(root):
    write(root, "src/Product/Worker.cs", "namespace Product;\nclass Worker { System.Action<int> Run = delegate(int x) { }; }\n")
    commit(root)
    assert [a.name for a in policy.measure_code_size(root).type_aggregates] == ["Product.Worker"]


def test_tracking_decides_whether_generated_source_counts(root):
    write(root, "src/Product/Generated/Included.g.cs", "namespace Product;\nclass Included {}\n")
    write(root, "tests/Outside.cs", "class TestOnly {}\n")
    commit(root)
    (root / "src/Untracked.cs").write_text("class Untracked {}\n", encoding="utf-8")
    assert policy.measure_code_size(root).production_nonblank == 2


def test_local_report_without_base_preserves_runtime_and_json_diagnostics(root, capsys):
    sized_type(root, 1999)
    write(root, "src/Product/View.axaml", "<View/>\n")
    write(root, "tools/crc-worker/src/worker.py", "x = 1\n")
    write(root, "profiles/a.json", "{}\n")
    write(root, "docs/contracts/b.json", "{}\n")
    commit(root)
    assert policy.validate_code_size_policy(root) == []
    output = capsys.readouterr().out
    assert "Source size: head 2000" in output
    assert "runtime 2 files / 2000 nonblank lines" in output
    assert "duplicate JSON 1 groups / 1 copies / 1 nonblank lines" in output
