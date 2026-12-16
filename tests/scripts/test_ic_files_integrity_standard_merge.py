# Copyright (c) 2026. All rights reserved.
"""Prove all five Standard Merge DP/TP bindings without CRC/header writes."""
from __future__ import annotations

import copy

import pytest

from test_ic_files_integrity import route_checker as route_checker


@pytest.fixture(params=[(ic, size) for ic, sizes in [('nt51950', ['256k', '512k', '1024k']),
                                                ('nt51951', ['512k', '1024k'])]
                       for size in sizes])
def standard_route(route_checker, request):
    tree = route_checker.Tree(route_checker.HERE)
    ic, size = request.param
    file = 'ic/' + ic + '.yaml'
    binding = next(b for b in tree.documents[file]['rules']
                   if b['id'] == ic + '-standard-merge-dp-perspective@' + ic + '-standard-merge-' + size)
    link, = binding['plan-bindings']
    return tree, file, binding, link


def test_empty_locations_prove_all_output_bytes(route_checker, standard_route):
    tree, file, binding, link = standard_route
    effective = route_checker.integrity_checks.effective_layout(route_checker, tree, file, binding, link)
    header, = [i for i in effective['integrity'] if i['id'] == 'header-crc']
    assert header['kind'] == 'preserve'
    assert header['sources'] == (['dp-input', 'ldc-input', 'tp-input']
                                 if file == 'ic/nt51951.yaml' else ['dp-input', 'tp-input'])
    assert header['processor-stages'] == []
    assert header['write-locations'] == []
    raw = tree.layout(file, link['layout'])
    assert next(i for i in raw['integrity'] if i['id'] == 'header-crc')['kind'] == 'unknown'
    unbound = copy.deepcopy(link)
    unbound.pop('integrity')
    result = route_checker.integrity_checks.effective_layout(route_checker, tree, file, binding, unbound)
    assert next(i for i in result['integrity'] if i['id'] == 'header-crc')['kind'] == 'unknown'


def test_missing_dp_seed_refuses_blank_output_bytes(route_checker, standard_route):
    tree, file, binding, link = standard_route
    plan = next(p for p in tree.rules[binding['rule']]['plans'] if p['id'] == link['plan'])
    plan['steps'] = []
    with pytest.raises(ValueError, match='IC header has blank or unproved bytes'):
        route_checker.integrity_checks.effective_layout(route_checker, tree, file, binding, link)


def test_mutable_source_refuses_preservation(route_checker, standard_route):
    tree, file, binding, link = standard_route
    plan = next(p for p in tree.rules[binding['rule']]['plans'] if p['id'] == link['plan'])
    source = plan['steps'][0]['from']
    (source[0] if isinstance(source, list) else source)['space'] = 'output-image'
    with pytest.raises(ValueError, match='IC header has an unproved writer'):
        route_checker.integrity_checks.effective_layout(route_checker, tree, file, binding, link)


def test_scalar_write_refuses_preservation(route_checker, standard_route):
    tree, file, binding, link = standard_route
    plan = next(p for p in tree.rules[binding['rule']]['plans'] if p['id'] == link['plan'])
    plan['steps'][0]['kind'] = 'transform'
    with pytest.raises(ValueError, match='IC header has an unproved writer'):
        route_checker.integrity_checks.effective_layout(route_checker, tree, file, binding, link)


def test_unproved_source_cannot_borrow_empty_location_proof(route_checker, standard_route):
    tree, file, binding, link = standard_route
    raw = tree.layout(file, link['layout'])
    next(i for i in raw['inputs'] if i['id'] == 'dp-input')['required'] = False
    with pytest.raises(ValueError, match='IC header has blank or unproved bytes'):
        route_checker.integrity_checks.effective_layout(route_checker, tree, file, binding, link)


def test_builtin_processor_refuses_empty_location_proof(route_checker, standard_route, monkeypatch):
    tree, file, binding, link = standard_route
    documents = copy.deepcopy(route_checker.builtin_documents())
    profile = next(p for p in documents if p.get('profileId') == binding['id'].split('@')[0])
    profile['processorStages'] = [{'processorStageId': 'unexpected-crc'}]
    monkeypatch.setattr(route_checker, 'builtin_documents', lambda: documents)
    with pytest.raises(ValueError, match='Empty header locations require the scoped Standard Merge copy proof'):
        route_checker.integrity_checks.effective_layout(route_checker, tree, file, binding, link)


def test_unconditional_ic_integrity_writer_is_refused(route_checker, standard_route):
    tree, file, binding, link = standard_route
    plan = next(p for p in tree.rules[binding['rule']]['plans'] if p['id'] == link['plan'])
    plan['post'][0].pop('when')
    with pytest.raises(ValueError, match='Standard Merge has an automatic integrity writer'):
        route_checker.integrity_checks.effective_layout(route_checker, tree, file, binding, link)


def test_selected_optional_source_requires_its_own_provenance(route_checker, standard_route):
    tree, file, binding, link = standard_route
    link['integrity'][0]['sources'].append('unproved-source')
    with pytest.raises(ValueError, match='IC header has an unproved writer'):
        route_checker.integrity_checks.effective_layout(route_checker, tree, file, binding, link)


@pytest.mark.parametrize("delta", [1, -1], ids=["gap", "overlap"])
def test_dp_leaf_copy_discontinuity_refuses_preservation(route_checker, standard_route, delta):
    tree, file, binding, link = standard_route
    layout = tree.layout(file, link['layout'])
    region = next(region for region in layout['regions'] if region['id'] == 'tp-overlay')
    region['start'] = hex(int(region['start'], 16) + delta)
    with pytest.raises(ValueError, match='IC header has an unproved writer'):
        route_checker.integrity_checks.effective_layout(route_checker, tree, file, binding, link)
