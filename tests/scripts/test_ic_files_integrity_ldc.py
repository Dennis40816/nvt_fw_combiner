# Copyright (c) 2026 MSP/FW3. All rights reserved.
"""Keep the approved LDC allowance inside the existing preservation proof."""
from __future__ import annotations

import ast
import copy
import inspect

import pytest

from test_ic_files_integrity import (
    route_baseline as route_baseline,
    route_checker as route_checker,
    selected,
)
from test_ic_files_route_declarations import sources as sources

ROUTE = 'route-7-nt51951-8-ab-merge-13-selector-free-22-nt51951-ab-merge-1024k'


@pytest.mark.parametrize('field,value', [('plan', 'unapproved'), ('layout', 'nt51951-standard-merge-512k'),
                                       ('facts', {'ldc-input': 'selected'})])
def test_standard_ldc_plan_name_allowance_keeps_every_other_field_exact(route_checker, sources, field, value):
    documents = copy.deepcopy(sources[0])
    row = next(row for document in documents.values() if 'routes' in document
               for row in document['routes'] if row['route-id'] ==
               'route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-256k')
    row['selections'][0][field] = value
    with pytest.raises(ValueError, match='Checked route selections differ'):
        route_checker.route_checks.admit(documents, *sources[1:])


@pytest.mark.parametrize('fault', [None, 'source', 'condition', 'order', 'published'])
def test_standard_whole_ldc_preservation_is_scoped_to_unselected_publication(
        route_checker, route_baseline, fault):
    tree = copy.deepcopy(route_baseline)
    route_id = 'route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-256k'
    file, binding, link = next(selected(tree, route_id))
    plan = next(p for p in tree.rules[binding['rule']]['plans'] if p['id'] == link['plan'])
    overlay = {'kind': 'overlay', 'id': 'overlay-ldc',
               'when': {'fact': 'ldc-input', 'kind': 'present'},
               'overlap': 'replace-existing',
               'from': [{'space': 'ldc-input', 'whole-file': True}],
               'to': {'space': 'output-image', 'region': 'dp-container'}, 'from-fields': []}
    plan['steps'] = plan['steps'][:2] + [overlay]
    if fault == 'source':
        overlay['from'][0]['space'] = 'tp-input'
    elif fault == 'condition':
        overlay.pop('when')
    elif fault == 'order':
        plan['steps'].reverse()
    elif fault == 'published':
        row = next(row for row in tree.routes['routes'] if row['routeId'] == route_id)
        row['selections'][0]['facts']['ldc-input'] = 'selected'
    if fault:
        with pytest.raises(ValueError, match='Standard LDC'):
            route_checker.integrity_checks.effective_layout(route_checker, tree, file, binding, link)
    else:
        result = route_checker.integrity_checks.effective_layout(route_checker, tree, file, binding, link)
        header = next(item for item in result['integrity'] if item['id'] == 'header-crc')
        assert header['sources'] == ['dp-input', 'tp-input']
        assert header['processor-stages'] == []


@pytest.fixture(params=[0, 1], ids=['common', 'desay'])
def ldc_route(route_checker, route_baseline, request):
    tree = copy.deepcopy(route_baseline)
    file, binding, link = list(selected(tree, ROUTE))[request.param]
    plan = next(p for p in tree.rules[binding['rule']]['plans'] if p['id'] == link['plan'])
    # Every negative starts from an accepted declaration, not the old count failure.
    route_checker.integrity_checks.effective_layout(route_checker, tree, file, binding, link)
    return tree, file, binding, link, plan


def test_ldc_allowance_preserves_header_provenance_and_unknown_base(route_checker, ldc_route):
    tree, file, binding, link, _ = ldc_route
    result = route_checker.integrity_checks.effective_layout(route_checker, tree, file, binding, link)
    header = next(i for i in result['integrity'] if i['id'] == 'header-crc')
    assert header['kind'] == 'preserve'
    assert header['sources'] == ['dp-ab-input', 'tp-a-input', 'tp-b-input']
    assert header['processor-stages'] == ['nt51951-ab-combiner']
    raw = next(i for i in tree.layout(file, link['layout'])['integrity'] if i['id'] == 'header-crc')
    assert raw['kind'] == 'unknown'


def test_ldc_allowance_refuses_changed_original_header_step(route_checker, ldc_route):
    tree, file, binding, link, plan = ldc_route
    step = next(s for s in plan['steps'] if s['id'] == 'import-postbuild-b-crc')
    step['from']['space'] = 'output-image'
    with pytest.raises(ValueError, match='AB copy/transform boundaries or source differ'):
        route_checker.integrity_checks.effective_layout(route_checker, tree, file, binding, link)


def test_ldc_allowance_refuses_copy_after_bank_transport(route_checker, ldc_route):
    tree, file, binding, link, plan = ldc_route
    step = next(s for s in plan['steps'] if s['id'] == 'copy-ldc')
    plan['steps'].remove(step)
    transport = next(s for s in plan['steps'] if s['id'] == 'copy-b-bank-to-combiner-work')
    plan['steps'].insert(plan['steps'].index(transport) + 1, step)
    with pytest.raises(ValueError, match='AB LDC copy declaration or order differs'):
        route_checker.integrity_checks.effective_layout(route_checker, tree, file, binding, link)


def test_ldc_allowance_refuses_removed_condition(route_checker, ldc_route):
    tree, file, binding, link, plan = ldc_route
    next(s for s in plan['steps'] if s['id'] == 'copy-ldc-b').pop('when')
    with pytest.raises(ValueError, match='AB LDC copy declaration or order differs'):
        route_checker.integrity_checks.effective_layout(route_checker, tree, file, binding, link)


def test_ldc_allowance_refuses_thirteen_steps(route_checker, ldc_route):
    tree, file, binding, link, plan = ldc_route
    extra = copy.deepcopy(next(s for s in plan['steps'] if s['id'] == 'copy-ldc-b'))
    extra['id'] = 'extra-ldc-copy'
    plan['steps'].append(extra)
    with pytest.raises(ValueError, match='AB operation count differs from built-in plan'):
        route_checker.integrity_checks.effective_layout(route_checker, tree, file, binding, link)


def test_ldc_allowance_refuses_same_copies_on_another_route(route_checker, ldc_route, monkeypatch):
    tree, file, binding, link, _ = ldc_route
    expected = route_checker.integrity_checks.effective_layout(route_checker, tree, file, binding, link)
    # Keep the complete NT51951 selection; only its allow-listed membership changes.
    row = next(row for row in tree.routes['routes'] if row.get('routeId') == ROUTE)
    row['routeId'] = ROUTE + '-unapproved'
    with pytest.raises(ValueError, match='AB operation count differs from built-in plan'):
        route_checker.integrity_checks.effective_layout(route_checker, tree, file, binding, link)

    # Remove only the route-id comparison in memory, retaining every other audit check.
    copies = route_checker.integrity_checks.ab_copies
    syntax = ast.parse(inspect.getsource(copies.audit))
    route_check, = [node for node in ast.walk(syntax) if isinstance(node, ast.Compare)
                   and isinstance(node.left, ast.Call)
                   and isinstance(node.left.func, ast.Attribute) and node.left.func.attr == 'get'
                   and ast.literal_eval(node.left.args[0]) == 'routeId']
    route_check.left = ast.Constant(ROUTE)
    namespace = copies.audit.__globals__.copy()
    exec(compile(ast.fix_missing_locations(syntax), '<route-check-removed>', 'exec'), namespace)
    with monkeypatch.context() as mutation:
        mutation.setattr(copies, 'audit', namespace['audit'])
        assert route_checker.integrity_checks.effective_layout(
            route_checker, tree, file, binding, link) == expected

    # With the whole audit disabled, region resolution and the remaining proof still pass.
    sources = set(next(item for item in expected['integrity'] if item['id'] == 'header-crc')['sources'])
    monkeypatch.setattr(copies, 'audit', lambda *args: sources)
    assert route_checker.integrity_checks.effective_layout(
        route_checker, tree, file, binding, link) == expected


def test_ldc_allowance_refuses_resolvable_copies_on_another_ic(route_checker, ldc_route, monkeypatch):
    tree, _, _, _, ldc_plan = ldc_route
    file, binding, link = next(selected(
        tree, 'route-7-nt51950-8-ab-merge-4-1-ic-21-nt51950-ab-merge-maps'))
    expected = route_checker.integrity_checks.effective_layout(route_checker, tree, file, binding, link)
    plan = next(p for p in tree.rules[binding['rule']]['plans'] if p['id'] == link['plan'])
    copies = copy.deepcopy(ldc_plan['steps'][4:6])
    # Use this layout's existing source/output regions rather than unresolved ldc-code.
    overlay = next(step for step in plan['steps'] if step['id'] == 'overlay-tpa-into-output')
    for step in copies:
        step['from'] = copy.deepcopy(overlay['from'])
        step['to'] = copy.deepcopy(overlay['to'])
        step['when'] = {'fact': 'tp-a-input', 'kind': 'present'}
    plan['steps'][4:4] = copies
    with pytest.raises(ValueError, match='AB operation count differs from built-in plan'):
        route_checker.integrity_checks.effective_layout(route_checker, tree, file, binding, link)
    sources = set(next(item for item in expected['integrity'] if item['id'] == 'header-crc')['sources'])
    monkeypatch.setattr(route_checker.integrity_checks.ab_copies, 'audit', lambda *args: sources)
    assert route_checker.integrity_checks.effective_layout(
        route_checker, tree, file, binding, link) == expected
