window.googleMaps = {

    showAddress: async function (elementId, address) {

        console.log("Adresse reçue :", address);

        if (typeof google === "undefined") {
            console.error("Google Maps n'est pas chargé.");
            return;
        }

        const mapElement = document.getElementById(elementId);

        if (!mapElement) {
            console.error("Élément map introuvable.");
            return;
        }

        const geocoder = new google.maps.Geocoder();

        try {
            const response = await geocoder.geocode({
                address: address
            });

            if (response.results.length === 0) {
                console.error("Adresse introuvable.");
                return;
            }

            const location =
                response.results[0].geometry.location;

            const map = new google.maps.Map(
                mapElement,
                {
                    center: location,
                    zoom: 15,
                    mapId: "DEMO_MAP_ID"
                }
            );

            const { AdvancedMarkerElement } =
                await google.maps.importLibrary("marker");

            new AdvancedMarkerElement({
                map: map,
                position: location,
                title: address
            });

        }
        catch (error) {
            console.error("Erreur Google Maps :", error);
        }
    },
    getUserLocation: function () {

        return new Promise((resolve, reject) => {

            if (!navigator.geolocation) {
                reject("La géolocalisation n'est pas disponible.");
                return;
            }

            navigator.geolocation.getCurrentPosition(
                position => {
                    resolve({
                        latitude: position.coords.latitude,
                        longitude: position.coords.longitude
                    });
                },
                error => {
                    reject("Impossible d'obtenir votre position.");
                }
            );
        });
    },

    getDistanceFromUser: async function (
        userLatitude,
        userLongitude,
        address
    ) {
        const geocoder = new google.maps.Geocoder();

        try {
            const response = await geocoder.geocode({
                address: address
            });

            if (response.results.length === 0) {
                return -1;
            }

            const location =
                response.results[0].geometry.location;

            const activityLatitude = location.lat();
            const activityLongitude = location.lng();

            // Calcul de la distance à vol d'oiseau
            const R = 6371;

            const lat1 = userLatitude * Math.PI / 180;
            const lat2 = activityLatitude * Math.PI / 180;

            const differenceLat =
                (activityLatitude - userLatitude) *
                Math.PI / 180;

            const differenceLong =
                (activityLongitude - userLongitude) *
                Math.PI / 180;

            const a =
                Math.sin(differenceLat / 2) *
                Math.sin(differenceLat / 2) +
                Math.cos(lat1) *
                Math.cos(lat2) *
                Math.sin(differenceLong / 2) *
                Math.sin(differenceLong / 2);

            const c =
                2 * Math.atan2(
                    Math.sqrt(a),
                    Math.sqrt(1 - a)
                );

            return R * c;
        }
        catch (error) {
            console.error(
                "Erreur calcul distance :",
                address,
                error
            );

            return -1;
        }
    }
};