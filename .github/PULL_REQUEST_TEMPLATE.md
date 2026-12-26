<!-- 
Thank you for contributing to LocalStack .NET Client! 
Please fill out this template to help us review your pull request.
-->

## 📝 Description

**What does this PR do?**
Provide a clear and concise description of the changes.

**Related Issue(s):**

- Fixes #(issue number)
- Closes #(issue number)
- Related to #(issue number)

## 🔄 Type of Change

- [ ] 🐛 Bug fix (non-breaking change that fixes an issue)
- [ ] ✨ New feature (non-breaking change that adds functionality)
- [ ] 💥 Breaking change (fix or feature that would cause existing functionality to not work as expected)
- [ ] 📚 Documentation update
- [ ] 🧹 Code cleanup/refactoring
- [ ] ⚡ Performance improvement
- [ ] 🧪 Test improvements
- [ ] 🔧 Build, CI, or tooling

## 🧪 Testing

**How has this been tested?**

Say what you ran and what you did not run.

**New tests:**
Name each new test and the defect that only it catches, or write "none" and how the change was proven.
See [testing style](https://github.com/localstack-dotnet/localstack-dotnet-client/blob/master/docs/engineering/testing-style.md#1-a-test-protects-the-product).

**Removed, shortened or skipped tests:**
Write "none", or name each test, the defect it caught, and what catches that defect now. A test from a published release also needs the maintainer's approval.

**Test Environment:**

- Emulator and version (LocalStack or Floci):
- .NET Versions Tested:
- Operating Systems:

## 📚 Documentation

- [ ] XML documentation comments added/updated for public APIs
- [ ] `README.md` updated (if needed), and its two copies under `src/` are equal to it
- [ ] `CHANGELOG.md` entry added for user-facing changes
- [ ] Breaking changes documented with impact and migration path

## ✅ Code Quality Checklist

- [ ] The [local check](https://github.com/localstack-dotnet/localstack-dotnet-client/blob/master/docs/engineering/quality-gates.md#completion-gate) passes, or the documented exemption applies
- [ ] The change passes the [slop review](https://github.com/localstack-dotnet/localstack-dotnet-client/blob/master/docs/engineering/slop-review.md), and every new suppression is named below
- [ ] No test skipped, weakened, or deleted to make the suite pass
- [ ] Commit messages follow [Conventional Commits](https://www.conventionalcommits.org/) and carry **no AI-attribution trailers**

## 🔍 Additional Notes

**Breaking Changes:**
If this is a breaking change, describe the impact and migration path for users.

**Performance Impact:**
Describe any performance implications of these changes.

**Dependencies:**
List any new dependencies or version changes.

## 🎯 Reviewer Focus Areas

**Please pay special attention to:**

- [ ] Where a request goes and which region signs it
- [ ] Public API and binary compatibility
- [ ] Differences between the targets (`netstandard2.0`, `net472`, Native AOT)
- [ ] Tests: a real defect that nothing catches, or a new test that protects nothing

---

By submitting this pull request, I confirm that:

- [ ] I have read and agree to the project's [Code of Conduct](https://github.com/localstack-dotnet/localstack-dotnet-client/blob/master/.github/CODE_OF_CONDUCT.md)
- [ ] I understand that this contribution may be subject to the [.NET Foundation CLA](https://github.com/localstack-dotnet/localstack-dotnet-client/blob/master/.github/CONTRIBUTING.md)
- [ ] My contribution is licensed under the same terms as the project (MIT License)
