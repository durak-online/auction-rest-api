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

minikube addons enable ingress

Write-Host "=== Building Docker images ===" -ForegroundColor Cyan

$services = @(
    @{ Name = "auction-webapi"; File = "Auction.WebApi/Dockerfile" },
    @{ Name = "auction-worker"; File = "Auction.Worker/Dockerfile" },
    @{ Name = "auction-signalr"; File = "Auction.SignalR/Dockerfile" },
    @{ Name = "auction-bots"; File = "Auction.Bots/Dockerfile" },
    @{ Name = "auction-ui"; File = "auction-ui/Dockerfile" }
)

foreach ($svc in $services) {
    Write-Host "Building $($svc.Name)..." -ForegroundColor Yellow
    # Собираем образы с тегом :latest
    docker build -t "$($svc.Name):latest" -f $svc.File .
    
    if ($LASTEXITCODE -ne 0) {
        Write-Host "Failed to build $($svc.Name)" -ForegroundColor Red
        exit 1
    }

    minikube image load "$($svc.Name):latest"
    if ($LASTEXITCODE -ne 0) {
        Write-Host "Failed to load $($svc.Name) into Minikube" -ForegroundColor Red
        exit 1
    }
}
Write-Host "All images built successfully." -ForegroundColor Green

Write-Host "=== Applying K8s manifests (via Kustomize) ===" -ForegroundColor Cyan

if (Test-Path "k8s/02-secret.yaml") {
    Write-Host "Applying local secrets from 02-secret.yaml..." -ForegroundColor Yellow
    kubectl apply -f k8s/02-secret.yaml
} else {
    Write-Host "WARNING: k8s/02-secret.yaml not found! Pods may fail to start." -ForegroundColor Red
}

kubectl apply -k ./

if ($LASTEXITCODE -ne 0) {
    Write-Host "Failed to apply manifests" -ForegroundColor Red
    exit 1
}

Write-Host "=== Restarting pods to pick up new images ===" -ForegroundColor Cyan
# Так как тег образа всегда :latest, K8s не поймет, что образ обновился. 
# Эта команда принудительно перезапустит поды и они подхватят новые образы.
kubectl rollout restart deployment -n auction

Write-Host "=== Waiting for pods to become ready ===" -ForegroundColor Cyan
kubectl wait --for=condition=ready pod -l app=webapi -n auction --timeout=60s
kubectl wait --for=condition=ready pod -l app=signalr -n auction --timeout=60s
kubectl wait --for=condition=ready pod -l app=ui -n auction --timeout=60s

Write-Host "Pods status:" -ForegroundColor Cyan
kubectl get pods -n auction

Write-Host "`nTo access the application, run this in a separate terminal:" -ForegroundColor Yellow
Write-Host "minikube tunnel" -ForegroundColor Magenta
Write-Host "Then open http://localhost in your browser." -ForegroundColor Yellow