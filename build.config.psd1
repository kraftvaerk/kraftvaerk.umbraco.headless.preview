# Repo-specific input for the shared build.ps1 (identical in every Kraftvaerk Umbraco package repo).
# Package identity and version: repo.props. Umbraco versions: Directory.Build.props.
@{
    TestProject       = 'tests/Kraftvaerk.Umbraco.Headless.Preview.Tests/Kraftvaerk.Umbraco.Headless.Preview.Tests.csproj'

    # Backoffice extension (Vite): build.ps1 build runs npm ci + npm run <BuildScript> here. $null = none.
    Extension         = $null

    # Example frontend started next to each site (run/e2e): node <NodeArguments> in Dir, with Env
    # ({Http}, {Https}, {Frontend} = this version's ports); ready when <ReadyPath> answers 200.
    Frontend          = @{
        Dir           = 'example-frontend'
        NodeArguments = @('node_modules/vite/bin/vite.js')
        Env           = @{ VITE_UMBRACO_BASE_URL = 'http://localhost:{Http}'; VITE_PORT = '{Frontend}' }
        ReadyPath     = '/preview'
    }

    # Dev sites and their fixed ports: 44<r><v> https, 54<r><v> http, 3<r><v> frontend; r = 3 for preview.
    Sites             = @{
        '17' = @{ Project = 'sites/v17/PreviewSite.V17.csproj'; Https = 44317; Http = 54317; Frontend = 3317 }
        '18' = @{ Project = 'sites/v18/PreviewSite.V18.csproj'; Https = 44318; Http = 54318; Frontend = 3318 }
        '19' = @{ Project = 'sites/v19/PreviewSite.V19.csproj'; Https = 44319; Http = 54319; Frontend = 3319 }
    }

    # A started site is ready when GET http://localhost:<http port><Path> answers 200 (and matches Match, if set):
    # here the uSync-seeded Home node through the Delivery API, i.e. installed and seeded.
    SiteReady         = @{
        Path    = '/umbraco/delivery/api/v2/content/item/3c9e8f20-6a1b-4d2c-8e3f-5a6b7c8d9e01'
        Headers = @{ 'Api-Key' = 'local-preview-api-key' }
    }

    # nupkg validation (besides lib/net10.0 + lib/net11.0, README, icon and the dependency ranges).
    UmbracoDependency = 'Umbraco.Cms'
    NupkgFiles        = @()
    # No backoffice client code in this package: nothing of that kind may sneak in.
    NupkgForbidden    = @('staticwebassets/*', 'contentFiles/*', 'content/*', '*App_Plugins*')
    UmbracoPackageManifest = $null
}
