## Summary

The membership gate stops exempting the holding page's route, `/not-invited`. A signed-in non-member who sends any request to that route, a POST say, is refused by the gate with the holding page and a 403, like on any other path, instead of reaching the page and getting antiforgery's 400. Nothing is exposed today; this removes an exemption that changes no response and would leave any handler added later at that route open to strangers.

## Acceptance criteria

### 1. A stranger's write to the holding page's route is refused by the gate

- **Given** a valid token for `stranger@example.com`, and a house whose member is `owner1@example.com`
- **When** they send a POST, a PUT, a DELETE and a PATCH to `/not-invited`, each with no body and no antiforgery token (one theory over the four methods)
- **Then** each response is 403 (not 400, 404 or 405), the body is the holding page (it shows `stranger@example.com` and "haven't been invited to a house yet"), and there is no `Location` header.
- **And** the body contains none of the member emails.

### 2. The gate has no exemption left

- **Given** the gate in `MembershipGate.InvokeAsync`
- **When** it decides whether to look up the caller
- **Then** the only request it passes without a membership lookup is one whose endpoint allows anonymous access (`/healthz`). It has no path condition for `/not-invited`.
- **And** `HoldingPagePath` is kept only if the re-execution still needs it (it does: it sets the path of the re-executed request), with its doc comment no longer saying it is a path a non-member may reach.

### 3. Nothing else about the gate changes

- **Given** the existing gate tests, apart from the two changes in the Notes
- **When** they run
- **Then** they all still pass: members get through (including a member's POST to a probe endpoint), a stranger's GET to `/`, `/nope` and `/not-invited` is a 403 holding page, `/not-invited-x` and `/not-invited/anything` are gated, no token is a 401 (also for `/not-invited`), `/healthz` is free of any lookup, and the holding-page branch adds no endpoints.

## Out of scope

- A member's POST to `/not-invited`. It passes the gate and is not specified or tested here.
- Any change to the holding page, the re-execution branch, `/healthz`, or the other gate behaviour.
- New tests for cases that pass with or without the exemption (a stranger's GET, HEAD or OPTIONS, or `/NOT-INVITED`).
- The architecture tests (`MembershipGateRules`). The owner removes its named exception for `POST /not-invited` after this merges.
- Editing the #103 spec. This spec replaces its assumption 8 and scenarios 7 and 9's exemption wording.

## Assumptions

1. The exemption for `/not-invited` is deleted, not narrowed to GET and HEAD. *(Confirmed by the owner.)* Since #103's final design, the re-executed request runs only the holding-page branch, which starts after the gate, so it never passes through the gate again. The exemption therefore changes no response: a stranger's direct request to `/not-invited`, with any method, is refused by the gate and re-executed into the same 403 holding page, and a member passes the gate and reaches the page anyway. A method check would keep code that does nothing, with tests that cannot fail.
2. This replaces #103's assumption 8 (the named exemption for `/not-invited`). *(Confirmed by the owner.)* #103's scenario 7's "only route the gate lets a non-member reach" and the case-insensitive `/NOT-INVITED` part of its scenario 9 no longer describe the gate. The stranger's direct request still gets the same 403 page, now from the gate.
3. Nothing else relies on the exemption. *(Confirmed from the code: the only references are the gate's condition, the re-execution's path, the page's `@page` route and the tests; a request with no token gets 401 from the fallback policy before the gate; the re-executed request runs the branch and skips the gate; `EndpointRules` and `/healthz` use `IAllowAnonymous`, not the exemption.)* If the implementer finds something that does rely on it, they stop and say what.
4. The re-executed request still runs as a GET, as today, so the refusal is the same page for every method. *(Unconfirmed: keeps the existing re-execution unchanged.)*
5. The `/NOT-INVITED` case is dropped from the existing non-member theory, because it only proved the exemption was case-insensitive and now passes for any path. *(Unconfirmed: the owner asked for tests that can't fail to go.)*

## Open questions

None.

## Size

About 30 changed lines: production 6 (logic and wiring), tests 24, test infrastructure 0, configuration and docs 0.

- Production: delete the `/not-invited` path condition so only the `IAllowAnonymous` check remains, and rewrite the constant's doc comment.
- Tests: scenario 1 as one theory over four methods (about 18), the rename and the dropped `/NOT-INVITED` case (about 6). `AccessApp.SendAsync` already takes a method and headers.

## Notes for the implementer

- The gate is `src/HouseTodoList.Web/MembershipGate.cs`. In `InvokeAsync`, remove the `|| context.Request.Path.Equals(HoldingPagePath, ...)` condition and keep the `IAllowAnonymous` skip. `ShowHoldingPageAsync` still sets `HoldingPagePath` on the re-executed request, so the constant stays. Make it `private` only if nothing else in the solution uses it (search the unit and architecture tests first), and fix its doc comment either way.
- Tests go in `tests/HouseTodoList.UnitTests/MembershipGateTests.cs`. Add one theory for POST, PUT, DELETE and PATCH to `/not-invited` as `stranger@example.com`, using `app.SendAsync(path, method, (AccessAuthentication.TokenHeader, token))` as `ANonMemberIsRefusedOnEveryPathBeforeAnyHandlerRuns` does. Assert 403, the holding page text, no `Location`, and no member emails. These fail on today's code. Add nothing that passes either way.
- Rename `TheHoldingPageExemptionIsExactNotAPrefix`, which claims to prove an exemption, to a sentence about what remains true, for example `PathsBesideTheHoldingPageRouteAreGatedLikeAnyOther`. Keep its body. Remove the `/NOT-INVITED` inline data from `ANonMemberGetsTheHoldingPageAndA403WithNothingAboutTheHouse`; keep `/not-invited`, which is a real direct request.
- Run the new theory against the unchanged gate first to see it fail with the 400 the issue describes, then delete the condition.
- Don't touch the architecture tests (`MembershipGateRules` and its `KnownGaps` entry). Read [ADR 0007](docs/adr/0007-cloudflare-access-identity-with-a-member-allowlist.md) and [the #103 spec](docs/specs/103-let-only-house-members-past-the-sign-in.md), assumptions 8, 10 and 14.
- Test names are PascalCase sentences, with blank lines between arrange, act and assert and no comments marking them.
- No human-owned file needs changing.
