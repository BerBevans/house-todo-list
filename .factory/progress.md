Status: blocked: awaiting answer

Done (uncommitted-build, not yet compiled or tested): the production side in tests/HouseTodoList.StubIssuer.
- csproj references Yarp.ReverseProxy.
- AppForwarder.cs: IHttpForwarder with one transformer (explicit Host, one fresh token via TokenSigner, stub-email cookie stripped).
- LocalIssuerApp.cs: AppUrl setting (default http://127.0.0.1:5200), AddHttpForwarder, catch-all `/{**path}` that forwards when signed in and answers 404 (405 for `/`) when signed out.
- SignInPages.cs: signed-in GET / is forwarded; the "Signed in as" page is gone.

Not done:
- Test infrastructure: a settable clock in LocalIssuerHost replacing FixedTimeProvider, a general SendAsync, and a FakeApp downstream host that records requests.
- New tests for criteria 1 to 11, and the test edits the spec lists (remove ThePageNamesTheSignedInEmailAndLinksToSwitch and TheEmailIsShownHtmlEncoded; fix SwitchingReplacesTheChosenEmail, TheSignInPagesAndRedirectCarryNoToken, EveryOtherPathIsNotFoundAndGivesNoToken).
- factory build and test (the lock files for the stub and UnitTests will change), then factory lines.

Why it stopped: a guardrail hook denied the Bash command I used to edit LocalIssuerHost.cs and create FakeApp.cs (a python heredoc plus a cat heredoc), saying it might print the environment. It does not print any environment. I did not retry another way round it.
