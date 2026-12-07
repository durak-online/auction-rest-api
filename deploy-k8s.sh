#!/usr/bin/env bash

set -euo pipefail

CYAN='\033[0;36m'
YELLOW='\033[0;33m'
GREEN='\033[0;32m'
RED='\033[0;31m'
DARK_GRAY='\033[0;90m'
NC='\033[0m' # No Color

echo -e "${CYAN}=== Checking Docker availability ===${NC}"
if ! docker version --format '{{.Server.Version}}' > /dev/null 2>&1; then
    echo -e "${RED}Docker is not running. Please start Docker first.${NC}"
    exit 1
fi
DOCKER_VERSION=$(docker version --format '{{.Server.Version}}')
echo -e "${GREEN}Docker version: ${DOCKER_VERSION}${NC}"

echo -e "${CYAN}=== Checking Minikube status ===${NC}"
MINIKUBE_STATUS=$(minikube status --format="{{.Host}}" || true)
if [ "$MINIKUBE_STATUS" != "Running" ]; then
    echo -e "${YELLOW}Minikube is not running. Starting...${NC}"
    minikube start --cpus=4 --memory=8192 --driver=docker
else
    echo -e "${GREEN}Minikube is already running.${NC}"
fi

minikube addons enable ingress > /dev/null

echo -e "${CYAN}=== Building Docker images ===${NC}"

echo -e "${DARK_GRAY}Fetching Minikube image list...${NC}"
MINIKUBE_IMAGES=$(minikube image ls --format=short)

# "image_name|Dockerfile_path|deployment_k8s_name"
SERVICES=(
    "auction-webapi|Auction.WebApi/Dockerfile|webapi"
    "auction-worker|Auction.Worker/Dockerfile|worker"
    "auction-signalr|Auction.SignalR/Dockerfile|signalr"
    "auction-bots|Auction.Bots/Dockerfile|bots"
    "auction-ui|auction-ui/Dockerfile|ui"
)

UPDATED_DEPLOYMENTS=()

for SVC in "${SERVICES[@]}"; do
    IFS='|' read -r NAME FILE DEPLOYMENT <<< "$SVC"
    
    echo -e "${YELLOW}Checking ${NAME}...${NC}"
    
    OLD_LAYERS=$(docker image inspect --format="{{json .RootFS.Layers}}" "${NAME}:latest" 2>/dev/null || echo "")
    
    docker build -t "${NAME}:latest" -f "$FILE" . > /dev/null
    if [ $? -ne 0 ]; then
        echo -e "${RED}Failed to build ${NAME}${NC}"
        exit 1
    fi
    
    NEW_LAYERS=$(docker image inspect --format="{{json .RootFS.Layers}}" "${NAME}:latest")

    IMAGE_EXISTS_IN_MINIKUBE=false
    while read -r img; do
        if [[ "$img" == *"${NAME}:latest" ]]; then
            IMAGE_EXISTS_IN_MINIKUBE=true
            break
        fi
    done <<< "$MINIKUBE_IMAGES"
    
    if [ "$OLD_LAYERS" != "$NEW_LAYERS" ] || [ -z "$OLD_LAYERS" ] || [ "$IMAGE_EXISTS_IN_MINIKUBE" = false ]; then
        echo -e "${CYAN}  -> Image layers changed! Loading into Minikube...${NC}"
        minikube image load "${NAME}:latest"
        if [ $? -ne 0 ]; then
            echo -e "${RED}Failed to load ${NAME} into Minikube${NC}"
            exit 1
        fi
        
        if kubectl get deployment "${DEPLOYMENT}" -n auction >/dev/null 2>&1; then
            UPDATED_DEPLOYMENTS+=("$DEPLOYMENT")
        else
            echo -e "${DARK_GRAY}  -> Deployment ${DEPLOYMENT} does not exist yet. It will be created with the new image.${NC}"
        fi
    else
        echo -e "${DARK_GRAY}  -> Image layers unchanged. Skipping load and restart.${NC}"
    fi
done
echo -e "${GREEN}All images were checked${NC}"

echo -e "${CYAN}=== Applying K8s manifests (via Kustomize) ===${NC}"

echo -e "${DARK_GRAY}Ensuring namespace 'auction' exists...${NC}"
kubectl create namespace auction --dry-run=client -o yaml | kubectl apply -f - > /dev/null

if [ -f "k8s/02-secret.yaml" ]; then
    echo -e "${YELLOW}Applying local secrets from 02-secret.yaml...${NC}"
    kubectl apply -f k8s/02-secret.yaml
else
    echo -e "${RED}k8s/02-secret.yaml not found! Some pods need secrets. Please, create this file${NC}"
    exit 1
fi

if [ $? -ne 0 ]; then
    echo -e "${RED}Failed to apply k8s/02-secret.yaml${NC}"
    exit 1
fi

kubectl apply -k ./

if [ $? -ne 0 ]; then
    echo -e "${RED}Failed to apply manifests${NC}"
    exit 1
fi

echo -e "${CYAN}=== Restarting pods to pick up new images ===${NC}"
if [ ${#UPDATED_DEPLOYMENTS[@]} -gt 0 ]; then
    for DEP in "${UPDATED_DEPLOYMENTS[@]}"; do
        echo -e "${YELLOW}Restarting deployment/${DEP}...${NC}"
        kubectl rollout restart deployment/"$DEP" -n auction > /dev/null
    done

    echo -e "${CYAN}=== Waiting for rollout to complete ===${NC}"
    for DEP in "${UPDATED_DEPLOYMENTS[@]}"; do
        kubectl rollout status deployment/"$DEP" -n auction --timeout=120s
    done
else
    echo -e "${GREEN}No image changes detected. Pods not restarted.${NC}"
fi

echo -e "${CYAN}Pods status:${NC}"
kubectl get pods -n auction

echo -e "\n${YELLOW}To access the application, run this in a separate terminal:${NC}"
echo -e "${DARK_GRAY}minikube tunnel${NC}"
echo -e "${YELLOW}Then open http://localhost in your browser.${NC}"