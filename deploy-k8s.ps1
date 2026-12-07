$ErrorActionPreference = "Stop"

Write-Host "=== Checking Docker availability ===" -ForegroundColor Cyan
try {
    $dockerVersion = docker version --format "{{.Server.Version}}" 2>$null
    if (-not $dockerVersion) {
        throw "Docker daemon is not running"
    }
    Write-Host "Docker version: $dockerVersion" -ForegroundColor Green
} catch {
    Write-Host "Docker is not running. Please start Docker Desktop first." -ForegroundColor Red
    Write-Host "Then run this script again." -ForegroundColor Red
    exit 1
}

Write-Host "=== Checking Minikube status ===" -ForegroundColor Cyan
$minikubeStatus = minikube status --format="{{.Host}}"
if ($minikubeStatus -ne "Running") {
    Write-Host "Minikube is not running. Starting..." -ForegroundColor Yellow
    minikube start --cpus=4 --memory=8192 --driver=docker
} else {
    Write-Host "Minikube is already running." -ForegroundColor Green
}

minikube addons enable ingress | Out-Null

Write-Host "=== Building Docker images ===" -ForegroundColor Cyan

Write-Host "Fetching Minikube image list..." -ForegroundColor DarkGray
$minikubeImages = minikube image ls --format=short

$services = @(
    @{ Name = "auction-webapi"; File = "Auction.WebApi/Dockerfile"; Deployment = "webapi" },
    @{ Name = "auction-worker"; File = "Auction.Worker/Dockerfile"; Deployment = "worker" },
    @{ Name = "auction-signalr"; File = "Auction.SignalR/Dockerfile"; Deployment = "signalr" },
    @{ Name = "auction-bots"; File = "Auction.Bots/Dockerfile"; Deployment = "bots" },
    @{ Name = "auction-ui"; File = "auction-ui/Dockerfile"; Deployment = "ui" }
)

$updatedDeployments = @()

foreach ($svc in $services) {
    Write-Host "Checking $($svc.Name)..." -ForegroundColor Yellow
    
    $oldLayers = ""
    $oldCheck = docker image inspect --format="{{json .RootFS.Layers}}" "$($svc.Name):latest" 2>$null
    if ($LASTEXITCODE -eq 0 -and $oldCheck) { 
        $oldLayers = $oldCheck.Trim() 
    }
    
    docker build -t "$($svc.Name):latest" -f $svc.File . | Out-Null
    if ($LASTEXITCODE -ne 0) {
        Write-Host "Failed to build $($svc.Name)" -ForegroundColor Red
        exit 1
    }

    $newLayers = (docker image inspect --format="{{json .RootFS.Layers}}" "$($svc.Name):latest").Trim()

    $imageExistsInMinikube = $false
    foreach ($img in $minikubeImages) {
        if ($img -match "$($svc.Name):latest$") {
            $imageExistsInMinikube = $true
            break
        }
    }

    if ($oldLayers -ne $newLayers -or [string]::IsNullOrWhiteSpace($oldLayers) -or -not $imageExistsInMinikube) {
        Write-Host "  -> Image layers changed! Loading into Minikube..." -ForegroundColor Cyan
        minikube image load "$($svc.Name):latest"
        if ($LASTEXITCODE -ne 0) {
            Write-Host "Failed to load $($svc.Name) into Minikube" -ForegroundColor Red
            exit 1
        }
        
        kubectl get deployment $($svc.Deployment) -n auction >$null 2>&1
        if ($LASTEXITCODE -eq 0) {
            $updatedDeployments += $svc.Deployment
        } else {
            Write-Host "  -> Deployment $($svc.Deployment) does not exist yet. It will be created with the new image." -ForegroundColor DarkGray
        }
    } else {
        Write-Host "  -> Image layers unchanged. Skipping load and restart." -ForegroundColor DarkGray
    }
}
Write-Host "All images were checked" -ForegroundColor Green

Write-Host "=== Applying K8s manifests (via Kustomize) ===" -ForegroundColor Cyan

Write-Host "Ensuring namespace 'auction' exists..." -ForegroundColor DarkGray
kubectl create namespace auction --dry-run=client -o yaml | kubectl apply -f - | Out-Null

if (Test-Path "k8s/02-secret.yaml") {
    Write-Host "Applying local secrets from 02-secret.yaml..." -ForegroundColor Yellow
    kubectl apply -f k8s/02-secret.yaml
} else {
    Write-Host "k8s/02-secret.yaml not found! Some pods need secrets/ Please, create this file" -ForegroundColor Red
    exit 1
}

if ($LASTEXITCODE -ne 0) {
    Write-Host "Failed to apply k8s/02-secret.yaml" -ForegroundColor Red
    exit 1
}

kubectl apply -k ./

if ($LASTEXITCODE -ne 0) {
    Write-Host "Failed to apply manifests" -ForegroundColor Red
    exit 1
}

Write-Host "=== Restarting pods to pick up new images ===" -ForegroundColor Cyan
if ($updatedDeployments.Count -gt 0) {
    foreach ($dep in $updatedDeployments) {
        Write-Host "Restarting deployment/$dep..." -ForegroundColor Yellow
        kubectl rollout restart deployment/$dep -n auction | Out-Null
    }

    Write-Host "=== Waiting for rollout to complete ===" -ForegroundColor Cyan
    foreach ($dep in $updatedDeployments) {
        kubectl rollout status deployment/$dep -n auction --timeout=120s
    }
} else {
    Write-Host "No image changes detected. Pods not restarted." -ForegroundColor Green
}

Write-Host "Pods status:" -ForegroundColor Cyan
kubectl get pods -n auction

Write-Host "`nTo access the application, run this in a separate terminal:" -ForegroundColor Yellow
Write-Host "minikube tunnel" -ForegroundColor Magenta
Write-Host "Then open http://localhost in your browser." -ForegroundColor Yellow