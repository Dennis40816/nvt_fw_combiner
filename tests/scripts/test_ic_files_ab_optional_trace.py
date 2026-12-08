"""Keep optional AB trace membership tied to declared optional input predicates."""

import copy

import pytest

from scripts import check_ic_files as checker
from scripts import ic_files_static_trace as static_trace


@pytest.mark.parametrize('selected', [False, True])
@pytest.mark.parametrize('validation', [False, True])
@pytest.mark.parametrize('ic', ['NT51950', 'NT51951'])
def test_optional_ab_trace_consumes_both_branches(selected, validation, ic):
    layout = {'id': 'ab', 'inputs': [
        {'id': 'ldc', 'required': False, 'count': {'min': 0}}]}
    step = {'kind': 'check-non-uniform' if validation else 'copy', 'id': 'ldc-check',
            'diagnostic': 'LDC_CHECK', 'when': {'fact': 'ldc', 'kind': 'present'}}
    plan = {'uses-inputs': ['ldc'], 'pre': [step], 'steps': [], 'post': []}
    trace = {'operations': [], 'validations': []}
    if validation:
        trace['validations'].append({'rule-id': 'ldc-check', 'issue-code': 'LDC_CHECK'})
    else:
        trace['operations'].append({'operation-id': 'ldc-check'})
        plan['steps'].append({'kind': 'copy', 'id': 'without-ldc',
                              'when': {'fact': 'ldc', 'kind': 'absent'}})
        trace['operations'].append({'operation-id': 'without-ldc'})
    row = {'ic': ic, 'workflow': 'ab-merge', 'profiles': [{'static-trace': trace}]}
    facts = {'ldc': 'present'} if selected else {}

    static_trace.check_membership(row, layout, plan, facts, checker.matches)

    missing = copy.deepcopy(row)
    missing['profiles'][0]['static-trace']['validations' if validation else 'operations'].clear()
    with pytest.raises(ValueError, match='StaticTrace.* membership differs'):
        static_trace.check_membership(missing, layout, plan, facts, checker.matches)
    required = copy.deepcopy(layout)
    required['inputs'][0]['required'] = True
    if not selected or not validation:
        with pytest.raises(ValueError, match='StaticTrace.* membership differs'):
            static_trace.check_membership(row, required, plan, facts, checker.matches)


def test_opposite_optional_branch_cannot_widen_standard_merge():
    layout = {'id': 'other', 'inputs': [
        {'id': 'ldc', 'required': False, 'count': {'min': 0}}]}
    plan = {'uses-inputs': ['ldc'], 'pre': [], 'post': [], 'steps': [
        {'kind': 'copy', 'id': 'without-ldc', 'when': {'fact': 'ldc', 'kind': 'absent'}}]}
    row = {'ic': 'NT51951', 'workflow': 'standard-merge', 'profiles': [{'static-trace': {
        'operations': [{'operation-id': 'without-ldc'}], 'validations': []}}]}
    with pytest.raises(ValueError, match='StaticTrace.Operations membership differs'):
        static_trace.check_membership(row, layout, plan, {'ldc': 'present'}, checker.matches)
