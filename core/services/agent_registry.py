"""Lazy re-export of the AI Chat action registry.

Media Downloader and Remote Hub import ``core.services.agent_registry``.
The registry itself lives in the AI module so the core app still imports
when AI Chat is not installed.
"""

from __future__ import annotations


def _source():
    from modules.AI import agent_registry

    return agent_registry


def get_registry():
    return _source().get_registry()


def register_action(*args, **kwargs):
    return _source().register_action(*args, **kwargs)


def __getattr__(name: str):
    return getattr(_source(), name)
