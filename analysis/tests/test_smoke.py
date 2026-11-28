"""Smoke tests: the package imports and the scientific stack is installed."""

import importlib

import pytest

import glucoinsight


def test_package_has_version() -> None:
    assert glucoinsight.__version__ == "0.1.0"


@pytest.mark.parametrize(
    "module",
    ["numpy", "pandas", "scipy", "sklearn", "statsmodels", "lifelines", "matplotlib"],
)
def test_scientific_stack_imports(module: str) -> None:
    importlib.import_module(module)
