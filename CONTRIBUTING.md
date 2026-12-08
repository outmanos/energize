# Contributing to Energize

Contributions to code, documentation, and translations are welcome. Please follow the [Kind Communication Guidelines](CODE_OF_CONDUCT.md)

## Using the issue tracker

Use GitHub Issues for bugs and feature requests. Search open and closed issues first. [Energize issue tracker](https://github.com/outmanos/energize/issues)

Report security issues privately to the maintainer. [Maintainer's GitHub profile](https://github.com/outmanos)

## Backlog tickets

The project backlog lives in [docs/tickets](docs/tickets/README.md). Each item is one Markdown ticket with a checked header and a clear done condition. Use GitHub Issues for external bug reports and feature requests; internal work and follow-ups belong in the ticket files.

The ticket check runs when ticket files are staged. Enable the repository hooks once per clone:

```text
git config core.hooksPath .githooks
```

Common commands:

```text
python -X utf8 tools/tickets.py list
python -X utf8 tools/tickets.py index
python -X utf8 tools/tickets.py check
```

## Bug reports

If possible, check whether the bug still happens on the main branch. Include:

- Steps to reproduce it
- What you expected and what happened
- Your Energize version and operating system
- Your desktop environment and display server for GUI issues

## Feature requests

Describe the problem and how it affects your workflow. Check the roadmap for related work. [Roadmap](docs/ROADMAP.md)

## Pull requests

Discuss larger changes in an issue first. Keep each pull request focused and match the surrounding code.

Set up the project using the build instructions, then run formatting, lint, and the tests that cover your change. Describe what you tested in the pull request. [Build instructions](README.md#windows-development)

AI-assisted contributions are welcome. Review every change yourself and be ready to explain it.

By contributing, you agree that your changes can be distributed under the project license. Keep license notices on any compatible third-party material you include.

## Translations

Translation files are in [Strings/en-US](apps/windows/Energize/Strings/en-US/Resources.resw) and [Strings/fr-FR](apps/windows/Energize/Strings/fr-FR/Resources.resw). You can add missing strings, improve wording or fix keyboard access keys.

If something is wrong or missing, [report a translation issue](https://github.com/outmanos/energize/issues) with the language, page or dialog, and the text you expected to see.