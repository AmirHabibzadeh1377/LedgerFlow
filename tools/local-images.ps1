# Build the same framework-dependent images from locally restored artifacts.
$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot/..").Path
Set-Location $root
$stage=New-Item -ItemType Directory -Force .local/images
foreach($role in 'Api','Worker'){
 $target=Join-Path $stage.FullName $role
 dotnet publish "src/LedgerFlow.$role" -c Release --no-restore -p:UseAppHost=false -o $target
 if($LASTEXITCODE){throw "Publish failed for $role"}
 $file=(Get-Content deploy/Dockerfile -Raw)
 $file=$file.Substring($file.IndexOf('FROM mcr.microsoft.com/dotnet/aspnet')).Replace('COPY --from=build /out .','COPY . .')
 $file|Set-Content "$target/Dockerfile"
 docker build --pull=false -t "deploy-$($role.ToLower())" $target
 if($LASTEXITCODE){throw "Image build failed for $role"}
}
docker tag deploy-api deploy-migrator
if($LASTEXITCODE){throw 'Migrator image failed'}
$web=New-Item -ItemType Directory -Force "$stage/Web"
Copy-Item web/admin/nginx.conf,web/admin/tls.sh $web.FullName
Copy-Item web/admin/dist/admin/browser -Recurse -Force -Destination $web.FullName
$file=Get-Content web/admin/Dockerfile -Raw
$file.Substring($file.IndexOf('FROM nginx:')).Replace('COPY --from=build /work/dist/admin/browser','COPY browser')|Set-Content "$web/Dockerfile"
docker build --pull=false -t deploy-web $web.FullName
if($LASTEXITCODE){throw 'Web image build failed'}
